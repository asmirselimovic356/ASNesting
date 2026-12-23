using System.Collections.ObjectModel;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Windows;
using Microsoft.Win32;
using IxMilia.Dxf;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace ASNesting;

public partial class MainWindow : Window
{
    private readonly ObservableCollection<DxfPartFile> _parts = new();
    private readonly ObservableCollection<SheetStock> _sheets = new();

    public MainWindow()
    {
        InitializeComponent();
        PartsGrid.ItemsSource = _parts;
        SheetsGrid.ItemsSource = _sheets;
        _sheets.Add(new SheetStock(3000, 1500, 1, 3, "Čelik"));
        _sheets.Add(new SheetStock(2500, 1250, 1, 3, "Čelik"));
        UpdateSummary();
    }

    private async void ImportDxf_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            Title = "Odaberite DXF pozicije",
            Filter = "DXF crteži (*.dxf)|*.dxf|Svi fajlovi (*.*)|*.*",
            Multiselect = true,
            CheckFileExists = true
        };
        if (dialog.ShowDialog() != true) return;

        ImportButton.IsEnabled = false;
        StatusText.Text = "Provjeravam i učitavam DXF fajlove…";
        var imported = 0;
        var skipped = 0;
        var errors = new List<string>();

        try
        {
            foreach (var path in dialog.FileNames)
            {
                var fullPath = Path.GetFullPath(path);
                if (_parts.Any(p => string.Equals(p.FullPath, fullPath, StringComparison.OrdinalIgnoreCase)))
                {
                    skipped++;
                    continue;
                }

                try
                {
                    var info = new FileInfo(fullPath);
                    if (!info.Exists || info.Length == 0)
                        throw new InvalidDataException("Fajl je prazan ili nije dostupan.");

                    // DXF parsiranje se izvršava van UI niti kako veći crteži ne bi blokirali prozor.
                    var summary = await Task.Run(() =>
                    {
                        var drawing = DxfFile.Load(fullPath);
                        var entities = drawing.Entities.ToList();
                        var supported = entities
                            .GroupBy(e => e.GetType().Name)
                            .OrderBy(g => g.Key)
                            .Select(g => $"{g.Key}: {g.Count()}")
                            .ToList();
                        return (Count: entities.Count, Types: string.Join(", ", supported));
                    });

                    if (summary.Count == 0)
                        throw new InvalidDataException("DXF je otvoren, ali ne sadrži entitete u Model Space-u.");

                    var preview = DxfPartFile.CreatePreview(fullPath, out var lengthMm, out var widthMm, out var hasClosedContour);
                    _parts.Add(new DxfPartFile(
                        _parts.Count + 1,
                        Path.GetFileNameWithoutExtension(fullPath),
                        fullPath,
                        summary.Count,
                        info.Length,
                        summary.Types,
                        preview,
                        lengthMm,
                        widthMm,
                        hasClosedContour));
                    imported++;
                }
                catch (Exception ex)
                {
                    errors.Add($"{Path.GetFileName(path)}: {ex.Message}");
                }
            }
        }
        finally
        {
            ImportButton.IsEnabled = true;
            UpdateSummary();
        }

        StatusText.Text = $"Uvezeno: {imported} | Preskočeno: {skipped} | Greške: {errors.Count}.";
        if (errors.Count > 0)
        {
            var message = string.Join(Environment.NewLine + Environment.NewLine, errors.Take(12));
            if (errors.Count > 12) message += Environment.NewLine + $"… i još {errors.Count - 12} grešaka.";
            MessageBox.Show("Neki DXF fajlovi nisu uvezeni:" + Environment.NewLine + Environment.NewLine + message,
                "ASNesting – provjera DXF-a", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
        else if (imported > 0)
        {
            MessageBox.Show($"Uspješno je učitano {imported} DXF fajlova. Unesite količinu za svaku poziciju u tabeli.",
                "Uvoz završen", MessageBoxButton.OK, MessageBoxImage.Information);
        }
    }

    private void StartNesting_Click(object sender, RoutedEventArgs e)
    {
        var timer = System.Diagnostics.Stopwatch.StartNew();
        NestingPreviewPanel.Items.Clear();
        if (_parts.Count == 0)
        {
            MessageBox.Show("Prvo uvezite DXF pozicije.", "ASNesting", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        ValidateAllParts();
        var invalid = _parts.Where(p => p.ValidationStatus == "GREŠKA").ToList();
        if (invalid.Count > 0)
        {
            var names = string.Join(Environment.NewLine, invalid.Take(10).Select(p => p.FileName + " – " + p.ValidationMessage));
            MessageBox.Show("Pozicije bez prepoznate zatvorene konture biće izostavljene iz testnog rasporeda:" + Environment.NewLine + names,
                "Provjera DXF pozicija", MessageBoxButton.OK, MessageBoxImage.Warning);
        }

        var remaining = _parts.Where(p => p.ValidationStatus != "GREŠKA" && p.Quantity > 0 && p.LengthMm > 0 && p.WidthMm > 0)
            .OrderByDescending(p => p.Priority).ThenByDescending(p => p.LengthMm * p.WidthMm)
            .Select(p => new RemainingPart { Part = p, Count = p.Quantity }).ToList();
        var results = new List<TestSheetResult>();
        var margin = ParsePositive(MarginBox.Text, 0);
        var gap = ParsePositive(PartGapBox.Text, 0);
        var stock = _sheets.Where(s => s.AvailableCount > 0 && s.WidthMm > 0 && s.HeightMm > 0).ToList();

        foreach (var sheetType in stock)
        {
            for (var sheetNo = 0; sheetNo < sheetType.AvailableCount && remaining.Any(p => p.Count > 0); sheetNo++)
            {
                var result = new TestSheetResult { Width = sheetType.WidthMm, Height = sheetType.HeightMm, Material = sheetType.Material };
                var x = margin; var y = margin; var rowHeight = 0.0;
                var progress = true;
                while (progress)
                {
                    progress = false;
                    foreach (var item in remaining.Where(p => p.Count > 0).ToList())
                    {
                        var w = item.Part.LengthMm; var h = item.Part.WidthMm; var rotate = false;
                        bool Fits(double pw, double ph) => pw + 2 * margin <= sheetType.WidthMm && ph + 2 * margin <= sheetType.HeightMm;
                        if (!Fits(w, h) && Fits(h, w)) { (w, h) = (h, w); rotate = true; }
                        if (!Fits(w, h)) continue;
                        if (x + w > sheetType.WidthMm - margin + 0.0001)
                        {
                            x = margin; y += rowHeight + gap; rowHeight = 0;
                        }
                        if (y + h > sheetType.HeightMm - margin + 0.0001) continue;
                        result.Placements.Add(new TestPlacement { Part = item.Part, X = x, Y = y, Width = w, Height = h, Rotated = rotate });
                        item.Count--; x += w + gap; rowHeight = Math.Max(rowHeight, h); progress = true;
                    }
                }
                if (result.Placements.Count > 0) results.Add(result);
            }
        }

        var notPlaced = remaining.Where(p => p.Count > 0).ToList();
        foreach (var item in notPlaced)
        {
            item.Part.ValidationStatus = "NE STANE";
            item.Part.ValidationMessage = $"Nije raspoređeno: {item.Count} kom.";
        }
        PartsGrid.Items.Refresh();

        var placedCount = results.Sum(s => s.Placements.Count);
        var requestedCount = _parts.Where(p => p.ValidationStatus != "GREŠKA").Sum(p => Math.Max(0, p.Quantity));
        var totalArea = results.Sum(s => s.Width * s.Height);
        var partArea = results.Sum(s => s.Placements.Sum(p => p.Width * p.Height));
        var utilization = totalArea > 0 ? partArea / totalArea * 100 : 0;
        for (var i = 0; i < results.Count; i++) NestingPreviewPanel.Items.Add(CreateSheetPreview(results[i], i + 1));
        timer.Stop();

        SheetsResultText.Text = results.Count.ToString();
        PartsResultText.Text = $"{placedCount} / {requestedCount}";
        UtilizationResultText.Text = $"{utilization:0.0}%";
        ScrapResultText.Text = $"{Math.Max(0, 100 - utilization):0.0}%";
        TimeResultText.Text = $"{timer.Elapsed.TotalSeconds:0.00}s";
        NestingStatusText.Text = $"Testni raspored završen. Smješteno {placedCount} od {requestedCount} komada; preostalo: {notPlaced.Sum(p => p.Count)} kom.";
        StatusText.Text = NestingStatusText.Text;
    }

    private System.Windows.UIElement CreateSheetPreview(TestSheetResult result, int number)
    {
        const double maxWidth = 460, maxHeight = 235;
        var scale = Math.Min(maxWidth / result.Width, maxHeight / result.Height);
        var canvasWidth = result.Width * scale; var canvasHeight = result.Height * scale;
        var canvas = new System.Windows.Controls.Canvas { Width = canvasWidth, Height = canvasHeight, Background = System.Windows.Media.Brushes.White };
        canvas.Children.Add(new System.Windows.Shapes.Rectangle { Width = canvasWidth, Height = canvasHeight, Stroke = System.Windows.Media.Brushes.DimGray, StrokeThickness = 1 });
        foreach (var placement in result.Placements)
        {
            var rect = new System.Windows.Shapes.Rectangle
            {
                Width = Math.Max(1, placement.Width * scale), Height = Math.Max(1, placement.Height * scale),
                Fill = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(218, 226, 211)),
                Stroke = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(53, 83, 65)), StrokeThickness = 1
            };
            System.Windows.Controls.Canvas.SetLeft(rect, placement.X * scale);
            System.Windows.Controls.Canvas.SetTop(rect, (result.Height - placement.Y - placement.Height) * scale);
            canvas.Children.Add(rect);
            var label = new System.Windows.Controls.TextBlock { Text = placement.Part.Number.ToString(), FontSize = 10, FontWeight = FontWeights.Bold, Foreground = System.Windows.Media.Brushes.Black };
            System.Windows.Controls.Canvas.SetLeft(label, (placement.X + placement.Width / 2) * scale - 6);
            System.Windows.Controls.Canvas.SetTop(label, (result.Height - placement.Y - placement.Height / 2) * scale - 7);
            canvas.Children.Add(label);
        }
        var card = new System.Windows.Controls.Border { Width = 490, Margin = new Thickness(5), Padding = new Thickness(10), Background = System.Windows.Media.Brushes.White, BorderBrush = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(210, 218, 226)), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(6) };
        var stack = new System.Windows.Controls.StackPanel();
        stack.Children.Add(new System.Windows.Controls.TextBlock { Text = $"LIM {number} | {result.Width:0} × {result.Height:0} mm | {result.Material}", FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 8) });
        stack.Children.Add(canvas);
        stack.Children.Add(new System.Windows.Controls.TextBlock { Text = $"Komada: {result.Placements.Count} | Popunjenost pravougaonih granica: {result.Placements.Sum(p => p.Width * p.Height) / (result.Width * result.Height) * 100:0.0}%", Foreground = System.Windows.Media.Brushes.DimGray, Margin = new Thickness(0, 8, 0, 0) });
        card.Child = stack;
        return card;
    }

    private sealed class RemainingPart { public DxfPartFile Part { get; set; } = null!; public int Count { get; set; } }
    private sealed class TestSheetResult
    {
        public double Width { get; set; } public double Height { get; set; } public string Material { get; set; } = "";
        public List<TestPlacement> Placements { get; } = new();
    }
    private sealed class TestPlacement
    {
        public DxfPartFile Part { get; set; } = null!; public double X { get; set; } public double Y { get; set; }
        public double Width { get; set; } public double Height { get; set; } public bool Rotated { get; set; }
    }

    private void RemovePartRow_Click(object sender, RoutedEventArgs e)
    {
        if (sender is System.Windows.Controls.Button button && button.Tag is DxfPartFile part)
        {
            _parts.Remove(part);
            for (var i = 0; i < _parts.Count; i++) _parts[i].Number = i + 1;
            UpdateSummary();
        }
    }

    private void RemoveSelected_Click(object sender, RoutedEventArgs e)
    {
        var selected = PartsGrid.SelectedItems.Cast<DxfPartFile>().ToList();
        foreach (var item in selected) _parts.Remove(item);
        UpdateSummary();
        StatusText.Text = selected.Count == 0 ? "Nije odabrana nijedna pozicija." : $"Uklonjeno pozicija: {selected.Count}.";
    }

    private void SaveList_Click(object sender, RoutedEventArgs e)
    {
        if (_parts.Count == 0)
        {
            MessageBox.Show("Lista je prazna. Prvo uvezite DXF pozicije.", "ASNesting");
            return;
        }

        var dialog = new SaveFileDialog
        {
            Title = "Sačuvaj ASNesting projekat",
            Filter = "ASNesting projekat (*.json)|*.json",
            FileName = "ASNesting_projekat.json"
        };
        if (dialog.ShowDialog() != true) return;

        var project = new
        {
            Version = 2,
            Created = DateTimeOffset.Now,
            MaterialSettings = new { Material = (MaterialBox.SelectedItem as System.Windows.Controls.ComboBoxItem)?.Content?.ToString(), ThicknessMm = ThicknessBox.Text, MarginMm = MarginBox.Text, GapMm = GapBox.Text },
            NestingSettings = new
            {
                Mode = SelectedText(NestingModeBox),
                PartPartDistanceMm = PartGapBox.Text,
                PartMaterialDistanceMm = EdgeDistanceBox.Text,
                MirrorControl = SelectedText(MirrorControlBox),
                RotationControl = SelectedText(RotationControlBox),
                NestingInHoles = NestInHolesCheck.IsChecked == true,
                StopWhenAllPartsNested = StopAllPartsCheck.IsChecked == true,
                StopAtScrapLimit = StopScrapCheck.IsChecked == true,
                ScrapLimitPercent = ScrapPercentBox.Text,
                StopAtTimeout = StopTimeoutCheck.IsChecked == true,
                TimeoutSeconds = TimeoutSecondsBox.Text
            },
            Parts = _parts,
            SheetStock = _sheets
        };
        File.WriteAllText(dialog.FileName,
            JsonSerializer.Serialize(project, new JsonSerializerOptions { WriteIndented = true }));
        StatusText.Text = "Projekat je sačuvan zajedno sa listom limova i parametrima.";
    }

    private static string? SelectedText(System.Windows.Controls.ComboBox combo) =>
        (combo.SelectedItem as System.Windows.Controls.ComboBoxItem)?.Content?.ToString();

    private void AddSheet_Click(object sender, RoutedEventArgs e)
    {
        _sheets.Add(new SheetStock(ParsePositive(SheetWidth.Text, 3000), ParsePositive(SheetHeight.Text, 1500), 1, ParsePositive(ThicknessBox.Text, 3), (MaterialBox.SelectedItem as System.Windows.Controls.ComboBoxItem)?.Content?.ToString() ?? "Čelik"));
        UpdateSheetSummary();
        StatusText.Text = "Dodat je novi format lima. Unesite dimenzije i količinu na stanju.";
    }

    private void RemoveSheet_Click(object sender, RoutedEventArgs e)
    {
        if (SheetsGrid.SelectedItem is SheetStock selected) _sheets.Remove(selected);
        UpdateSheetSummary();
    }

    private static double ParsePositive(string value, double fallback) => double.TryParse(value, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.CurrentCulture, out var n) && n > 0 ? n : fallback;

    private void PartsGrid_CellEditEnding(object sender, System.Windows.Controls.DataGridCellEditEndingEventArgs e) => Dispatcher.BeginInvoke(UpdateSummary);
    private void SheetsGrid_CellEditEnding(object sender, System.Windows.Controls.DataGridCellEditEndingEventArgs e) => Dispatcher.BeginInvoke(() => { UpdateSheetSummary(); ValidateAllParts(); });

    private void ExportDxf_Click(object sender, RoutedEventArgs e)
    {
        MessageBox.Show(
            "Automatski nesting i izvoz stvarnih složenih kontura još nisu implementirani. Ova funkcija trenutno nije dostupna za proizvodnju.",
            "ASNesting – funkcija u razvoju", MessageBoxButton.OK, MessageBoxImage.Information);
    }

    private void UpdateSummary()
    {
        PositionCountText.Text = _parts.Count.ToString();
        RequestedCountText.Text = _parts.Sum(p => Math.Max(0, p.Quantity)).ToString();
        EntityCountText.Text = _parts.Sum(p => p.EntityCount).ToString();
        UpdateSheetSummary();
        ValidateAllParts();
    }

    private void UpdateSheetSummary() => SheetInventorySummary.Text = "Limova na stanju: " + _sheets.Sum(s => Math.Max(0, s.AvailableCount)) + " | Formata: " + _sheets.Count;

    private void ValidateAllParts()
    {
        foreach (var part in _parts)
        {
            if (!part.HasClosedContour)
            {
                part.ValidationStatus = "GREŠKA";
                part.ValidationMessage = "Kontura nije zatvorena ili nije prepoznata.";
                continue;
            }
            var margin = ParsePositive(MarginBox.Text, 0);
            var fits = _sheets.Any(sheet => sheet.AvailableCount > 0 &&
                ((part.LengthMm + 2 * margin <= sheet.WidthMm && part.WidthMm + 2 * margin <= sheet.HeightMm) ||
                 (part.LengthMm + 2 * margin <= sheet.HeightMm && part.WidthMm + 2 * margin <= sheet.WidthMm)));
            part.ValidationStatus = fits ? "U REDU" : "NE STANE";
            part.ValidationMessage = fits ? "Može stati na ponuđeni lim." : "Prevelika za sve ponuđene limove.";
        }
        PartsGrid.Items.Refresh();
    }
}

public sealed class SheetStock
{
    public double WidthMm { get; set; }
    public double HeightMm { get; set; }
    public int AvailableCount { get; set; }
    public double ThicknessMm { get; set; }
    public string Material { get; set; }
    public SheetStock(double widthMm, double heightMm, int availableCount, double thicknessMm, string material)
    { WidthMm = widthMm; HeightMm = heightMm; AvailableCount = availableCount; ThicknessMm = thicknessMm; Material = material; }
}

public sealed class DxfPartFile
{
    public int Number { get; set; }
    public string FileName { get; set; }
    public string FullPath { get; set; }
    public int EntityCount { get; set; }
    public long Bytes { get; set; }
    public string EntitySummary { get; set; }
    public int Quantity { get; set; } = 1;
    public int Priority { get; set; } = 0;
    public double LengthMm { get; set; }
    public double WidthMm { get; set; }
    public bool HasClosedContour { get; set; }
    public string ValidationStatus { get; set; } = "PROVJERA";
    public string ValidationMessage { get; set; } = "";
    [JsonIgnore]
    public ImageSource? PreviewImage { get; set; }
    public string FileSize => Bytes < 1024 * 1024
        ? $"{Bytes / 1024.0:0.0} KB"
        : $"{Bytes / 1024.0 / 1024.0:0.00} MB";

    public DxfPartFile(int number, string fileName, string fullPath, int entityCount, long bytes, string entitySummary, ImageSource? previewImage, double lengthMm, double widthMm, bool hasClosedContour)
    {
        Number = number;
        LengthMm = lengthMm;
        WidthMm = widthMm;
        HasClosedContour = hasClosedContour;
        FileName = fileName;
        FullPath = fullPath;
        EntityCount = entityCount;
        Bytes = bytes;
        EntitySummary = entitySummary;
        PreviewImage = previewImage;
    }

    public static ImageSource? CreatePreview(string path, out double lengthMm, out double widthMm, out bool hasClosedContour)
    {
        lengthMm = 0;
        widthMm = 0;
        hasClosedContour = false;
        try
        {
            var file = DxfFile.Load(path);
            var paths = new List<List<Point>>();
            var circles = new List<(Point Center, double Radius, double Start, double End)>();
            var lineSegments = new List<(Point A, Point B)>();
            foreach (var entity in file.Entities)
            {
                var type = entity.GetType().Name;
                if (type == "DxfLine")
                {
                    var p1 = ReadPoint(entity, "P1");
                    var p2 = ReadPoint(entity, "P2");
                    if (p1.HasValue && p2.HasValue) { paths.Add(new() { p1.Value, p2.Value }); lineSegments.Add((p1.Value, p2.Value)); }
                }
                else if (type == "DxfCircle" || type == "DxfArc")
                {
                    var center = ReadPoint(entity, "Center");
                    var radius = ReadNumber(entity, "Radius");
                    if (center.HasValue && radius > 0)
                    {
                        var start = type == "DxfArc" ? ReadNumber(entity, "StartAngle") : 0;
                        var end = type == "DxfArc" ? ReadNumber(entity, "EndAngle") : 360;
                        circles.Add((center.Value, radius, start, end));
                        if (type == "DxfCircle") hasClosedContour = true;
                        else
                        {
                            var a0 = start * Math.PI / 180.0;
                            var a1 = end * Math.PI / 180.0;
                            lineSegments.Add((new Point(center.Value.X + radius * Math.Cos(a0), center.Value.Y + radius * Math.Sin(a0)), new Point(center.Value.X + radius * Math.Cos(a1), center.Value.Y + radius * Math.Sin(a1))));
                        }
                        else
                        {
                            var a0 = start * Math.PI / 180.0;
                            var a1 = end * Math.PI / 180.0;
                            var p0 = new Point(center.Value.X + radius * Math.Cos(a0), center.Value.Y + radius * Math.Sin(a0));
                            var p1 = new Point(center.Value.X + radius * Math.Cos(a1), center.Value.Y + radius * Math.Sin(a1));
                            // ARC endpoints are part of a connected outer profile or a paired hole circle.
                            lineSegments.Add((p0, p1));
                        }
                    }
                }
                else if (type == "DxfSpline")
                {
                    var points = SampleSplineControlPoints(entity);
                    if (points.Count > 1)
                    {
                        paths.Add(points);
                        lineSegments.Add((points[0], points[^1]));
                    }
                }
                else if (type == "DxfSpline")
                {
                    var points = SampleSplineControlPoints(entity);
                    if (points.Count > 1) { paths.Add(points); lineSegments.Add((points[0], points[^1])); }
                }
                else if (type.Contains("Polyline"))
                {
                    var vertices = entity.GetType().GetProperty("Vertices")?.GetValue(entity) as System.Collections.IEnumerable;
                    var points = new List<Point>();
                    if (vertices != null)
                    {
                        foreach (var vertex in vertices)
                        {
                            if (vertex == null) continue;
                            var point = ReadPoint(vertex, "Location") ?? ReadPoint(vertex, "Position") ?? ReadPoint(vertex, "Point");
                            if (!point.HasValue) point = new Point(ReadNumber(vertex, "X"), ReadNumber(vertex, "Y"));
                            points.Add(point.Value);
                        }
                    }
                    if (points.Count > 1)
                    {
                        paths.Add(points);
                        var closedValue = entity.GetType().GetProperty("IsClosed")?.GetValue(entity) ?? entity.GetType().GetProperty("Closed")?.GetValue(entity);
                        if (closedValue is bool closed && closed) hasClosedContour = true;
                    }
                }
            }
            foreach (var circle in circles)
            {
                var points = new List<Point>();
                var sweep = circle.End - circle.Start;
                if (sweep <= 0) sweep += 360.0;
                var count = Math.Max(12, (int)(Math.Abs(sweep) / 7.5));
                for (var i = 0; i <= count; i++)
                {
                    var angle = (circle.Start + sweep * i / count) * Math.PI / 180.0;
                    points.Add(new Point(circle.Center.X + circle.Radius * Math.Cos(angle), circle.Center.Y + circle.Radius * Math.Sin(angle)));
                }
                paths.Add(points);
            }
            if (lineSegments.Count > 0 && !hasClosedContour)
            {
                var degrees = new Dictionary<string, int>();
                string Key(Point p) => $"{Math.Round(p.X, 2):0.00}|{Math.Round(p.Y, 2):0.00}";
                foreach (var segment in lineSegments)
                {
                    var ka = Key(segment.A); var kb = Key(segment.B);
                    degrees[ka] = degrees.GetValueOrDefault(ka) + 1;
                    degrees[kb] = degrees.GetValueOrDefault(kb) + 1;
                }
                hasClosedContour = degrees.Count >= 3 && degrees.Values.All(v => v == 2);
            }
            var all = paths.SelectMany(p => p).ToList();
            if (all.Count == 0) return null;
            var minX = all.Min(p => p.X); var maxX = all.Max(p => p.X);
            var minY = all.Min(p => p.Y); var maxY = all.Max(p => p.Y);
            var width = Math.Max(0.001, maxX - minX); var height = Math.Max(0.001, maxY - minY);
            lengthMm = Math.Max(width, height);
            widthMm = Math.Min(width, height);
            const int pixelWidth = 276, pixelHeight = 162, pad = 10;
            var scale = Math.Min((pixelWidth - 2 * pad) / width, (pixelHeight - 2 * pad) / height);
            var visual = new DrawingVisual();
            using (var dc = visual.RenderOpen())
            {
                var pen = new Pen(new SolidColorBrush(Color.FromRgb(39, 91, 125)), 1.5);
                foreach (var poly in paths)
                {
                    if (poly.Count < 2) continue;
                    var geometry = new StreamGeometry();
                    using (var ctx = geometry.Open())
                    {
                        Point Map(Point p) => new(pad + (p.X - minX) * scale, pixelHeight - pad - (p.Y - minY) * scale);
                        ctx.BeginFigure(Map(poly[0]), false, false);
                        ctx.PolyLineTo(poly.Skip(1).Select(Map).ToList(), true, true);
                    }
                    geometry.Freeze();
                    dc.DrawGeometry(null, pen, geometry);
                }
            }
            var bitmap = new RenderTargetBitmap(pixelWidth, pixelHeight, 96, 96, PixelFormats.Pbgra32);
            bitmap.Render(visual);
            bitmap.Freeze();
            return bitmap;
        }
        catch { return null; }
    }

    private static List<Point> SampleSplineControlPoints(object spline)
    {
        var property = spline.GetType().GetProperty("ControlPoints")
            ?? spline.GetType().GetProperty("ControlPoints3D");
        var value = property?.GetValue(spline);
        var controls = new List<Point>();
        if (value is System.Collections.IEnumerable items)
        {
            foreach (var item in items)
            {
                if (item == null) continue;
                var x = item.GetType().GetProperty("X")?.GetValue(item);
                var y = item.GetType().GetProperty("Y")?.GetValue(item);
                if (x != null && y != null)
                    controls.Add(new Point(
                        Convert.ToDouble(x, System.Globalization.CultureInfo.InvariantCulture),
                        Convert.ToDouble(y, System.Globalization.CultureInfo.InvariantCulture)));
            }
        }
        if (controls.Count < 2) return controls;

        var result = new List<Point>();
        if (controls.Count == 4)
        {
            for (var i = 0; i <= 100; i++)
            {
                var t = i / 100.0;
                var u = 1 - t;
                result.Add(new Point(
                    u * u * u * controls[0].X + 3 * u * u * t * controls[1].X + 3 * u * t * t * controls[2].X + t * t * t * controls[3].X,
                    u * u * u * controls[0].Y + 3 * u * u * t * controls[1].Y + 3 * u * t * t * controls[2].Y + t * t * t * controls[3].Y));
            }
        }
        else
        {
            for (var i = 0; i < controls.Count - 1; i++)
                for (var step = 0; step < 20; step++)
                {
                    var t = step / 20.0;
                    result.Add(new Point(
                        controls[i].X + (controls[i + 1].X - controls[i].X) * t,
                        controls[i].Y + (controls[i + 1].Y - controls[i].Y) * t));
                }
            result.Add(controls[^1]);
        }
        return result;
    }

    private static List<Point> SampleSplineControlPoints(object spline)
    {
        var type = spline.GetType();
        var value = type.GetProperty("ControlPoints")?.GetValue(spline) ?? type.GetProperty("ControlPoints3D")?.GetValue(spline);
        var points = new List<Point>();
        if (value is System.Collections.IEnumerable items)
            foreach (var item in items)
            {
                if (item == null) continue;
                var x = item.GetType().GetProperty("X")?.GetValue(item);
                var y = item.GetType().GetProperty("Y")?.GetValue(item);
                if (x != null && y != null) points.Add(new Point(Convert.ToDouble(x, System.Globalization.CultureInfo.InvariantCulture), Convert.ToDouble(y, System.Globalization.CultureInfo.InvariantCulture)));
            }
        if (points.Count != 4) return points;
        var sampled = new List<Point>();
        for (var i = 0; i <= 100; i++)
        {
            var t = i / 100.0; var u = 1 - t;
            sampled.Add(new Point(u*u*u*points[0].X + 3*u*u*t*points[1].X + 3*u*t*t*points[2].X + t*t*t*points[3].X,
                                  u*u*u*points[0].Y + 3*u*u*t*points[1].Y + 3*u*t*t*points[2].Y + t*t*t*points[3].Y));
        }
        return sampled;
    }

    private static Point? ReadPoint(object source, string property)
    {
        var value = source.GetType().GetProperty(property)?.GetValue(source);
        if (value == null) return null;
        return new Point(ReadNumber(value, "X"), ReadNumber(value, "Y"));
    }

    private static double ReadNumber(object source, string property)
    {
        var value = source.GetType().GetProperty(property)?.GetValue(source);
        return value == null ? 0 : Convert.ToDouble(value, System.Globalization.CultureInfo.InvariantCulture);
    }
}
