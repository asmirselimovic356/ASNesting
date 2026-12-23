using System.Collections.ObjectModel;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Windows;
using Microsoft.Win32;
using IxMilia.Dxf;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using PdfSharp.Pdf;
using PdfSharp.Drawing;

namespace ASNesting;

public partial class MainWindow : Window
{
    private readonly ObservableCollection<DxfPartFile> _parts = new();
    private readonly ObservableCollection<SheetStock> _sheets = new();
    private List<TestSheetResult> _lastNestingResults = new();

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

                    var preview = DxfPartFile.CreatePreview(fullPath, out var lengthMm, out var widthMm, out var hasClosedContour, out var contours);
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
                        hasClosedContour,
                        contours));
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
        _lastNestingResults = results;
        var margin = ParsePositive(MarginBox.Text, 0);
        var gap = ParsePositive(PartGapBox.Text, 0);
        var stock = _sheets.Where(s => s.AvailableCount > 0 && s.WidthMm > 0 && s.HeightMm > 0).ToList();

        foreach (var sheetType in stock)
        {
            for (var sheetNo = 0; sheetNo < sheetType.AvailableCount && remaining.Any(p => p.Count > 0); sheetNo++)
            {
                var result = new TestSheetResult { Width = sheetType.WidthMm, Height = sheetType.HeightMm, Material = sheetType.Material };
                var progress = true;
                while (progress)
                {
                    progress = false;
                    foreach (var item in remaining.Where(p => p.Count > 0)
                                 .OrderByDescending(p => p.Part.Priority)
                                 .ThenByDescending(p => p.Part.LengthMm * p.Part.WidthMm).ToList())
                    {
                        var outline = item.Part.Contours.OrderByDescending(PolygonArea).FirstOrDefault();
                        if (outline == null || !PolygonNesting.TryPlace(outline, sheetType.WidthMm, sheetType.HeightMm,
                                margin, gap, result.Placements.Select(p => p.Polygon).ToList(),
                                out var placedPolygon, out var x, out var y, out var w, out var h, out var rotation))
                            continue;
                        result.Placements.Add(new TestPlacement
                        {
                            Part = item.Part, X = x, Y = y, Width = w, Height = h,
                            Polygon = placedPolygon, RotationDegrees = rotation
                        });
                        item.Count--;
                        progress = true;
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
        var partArea = results.Sum(s => s.Placements.Sum(p => Math.Abs(PolygonArea(p.Polygon))));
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
            var geometry = new StreamGeometry();
            using (var ctx = geometry.Open())
            {
                Point Map(Point p) => new(p.X * scale, (result.Height - p.Y) * scale);
                ctx.BeginFigure(Map(placement.Polygon[0]), true, true);
                ctx.PolyLineTo(placement.Polygon.Skip(1).Select(Map).ToList(), true, true);
            }
            geometry.Freeze();
            canvas.Children.Add(new System.Windows.Shapes.Path
            {
                Data = geometry,
                Fill = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(218, 226, 211)),
                Stroke = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(53, 83, 65)),
                StrokeThickness = 1
            });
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

    private static double PolygonArea(IReadOnlyList<Point> polygon)
    {
        double area = 0;
        for (int i = 0; i < polygon.Count - 1; i++)
            area += polygon[i].X * polygon[i + 1].Y - polygon[i + 1].X * polygon[i].Y;
        return area / 2.0;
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
        public double Width { get; set; } public double Height { get; set; } public bool Rotated { get; set; } public int RotationDegrees { get; set; } public List<Point> Polygon { get; set; } = new();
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
        if (NestingPreviewPanel.Items.Count == 0)
        {
            MessageBox.Show("Prvo pokrenite nesting kako bi postojao raspored za izvoz.", "ASNesting");
            return;
        }
        var dialog = new SaveFileDialog { Title = "Izvezi nesting u DXF", Filter = "DXF crtež (*.dxf)|*.dxf", FileName = "ASNesting_nesting.dxf" };
        if (dialog.ShowDialog() != true) return;
        try
        {
            var lines = new List<string>
            {
                "0","SECTION","2","HEADER","9","$ACADVER","1","AC1015","9","$INSUNITS","70","4",
                "0","ENDSEC","0","SECTION","2","TABLES","0","TABLE","2","LAYER","70","1",
                "0","LAYER","2","CUT","70","0","62","7","6","CONTINUOUS","0","ENDTAB","0","ENDSEC",
                "0","SECTION","2","ENTITIES"
            };
            int exported = 0;
            foreach (var sheet in _lastNestingResults)
            foreach (var placement in sheet.Placements)
            {
                var sourceOuter = placement.Part.Contours.OrderByDescending(PolygonArea).FirstOrDefault();
                if (sourceOuter == null) continue;
                var minX = sourceOuter.Select(pt => RotateForExport(pt, placement.RotationDegrees).X).Min();
                var minY = sourceOuter.Select(pt => RotateForExport(pt, placement.RotationDegrees).Y).Min();
                foreach (var contour in placement.Part.Contours)
                {
                    var points = contour.Select(pt =>
                    {
                        var rotated = RotateForExport(pt, placement.RotationDegrees);
                        return new Point(rotated.X - minX + placement.X, rotated.Y - minY + placement.Y);
                    }).ToList();
                    if (points.Count < 4) continue;
                    lines.AddRange(new[] { "0","LWPOLYLINE","100","AcDbEntity","8","CUT","100","AcDbPolyline","90", (points.Count-1).ToString(System.Globalization.CultureInfo.InvariantCulture),"70","1" });
                    foreach (var pt in points.Take(points.Count - 1))
                    {
                        lines.Add("10"); lines.Add(pt.X.ToString("0.######", System.Globalization.CultureInfo.InvariantCulture));
                        lines.Add("20"); lines.Add(pt.Y.ToString("0.######", System.Globalization.CultureInfo.InvariantCulture));
                    }
                    exported++;
                }
            }
            lines.AddRange(new[] { "0","ENDSEC","0","EOF" });
            File.WriteAllText(dialog.FileName, string.Join(Environment.NewLine, lines), System.Text.Encoding.ASCII);
            StatusText.Text = $"DXF izvezen: {exported} zatvorenih kontura.";
            MessageBox.Show($"Izvezeno je {exported} kontura u DXF. Konture su na sloju CUT; prije rezanja provjerite crtež u CAM programu.", "DXF izvoz", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show("Izvoz nije uspio: " + ex.Message, "ASNesting", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void PdfReport_Click(object sender, RoutedEventArgs e)
    {
        if (_lastNestingResults.Count == 0)
        {
            MessageBox.Show("Prvo pokrenite nesting kako bi postojao raspored za izvještaj.", "ASNesting");
            return;
        }
        var dialog = new SaveFileDialog { Title = "Sačuvaj PDF izvještaj nestinga", Filter = "PDF dokument (*.pdf)|*.pdf", FileName = "ASNesting_izvjestaj.pdf" };
        if (dialog.ShowDialog() != true) return;
        try
        {
            var document = new PdfDocument();
            document.Info.Title = "ASNesting – izvještaj nestinga";
            var titleFont = new XFont("Arial", 15, XFontStyle.Bold);
            var normalFont = new XFont("Arial", 9, XFontStyle.Regular);
            var boldFont = new XFont("Arial", 9, XFontStyle.Bold);
            var smallFont = new XFont("Arial", 7, XFontStyle.Regular);
            int sheetNo = 0;
            foreach (var sheet in _lastNestingResults)
            {
                sheetNo++;
                var page = document.AddPage();
                page.Size = PdfSharp.PageSize.A4;
                page.Orientation = PdfSharp.PageOrientation.Landscape;
                using var gfx = XGraphics.FromPdfPage(page);
                gfx.DrawString($"ASNESTING – LIM {sheetNo}", titleFont, XBrushes.DarkSlateGray, new XRect(28, 20, 520, 26), XStringFormats.TopLeft);
                gfx.DrawString($"{sheet.Width:0} × {sheet.Height:0} mm    |    {sheet.Material}", normalFont, XBrushes.DimGray, new XRect(28, 48, 520, 18), XStringFormats.TopLeft);

                const double areaX = 28, areaY = 76, areaW = 535, areaH = 475;
                var scale = Math.Min((areaW - 12) / sheet.Width, (areaH - 12) / sheet.Height);
                var drawW = sheet.Width * scale;
                var drawH = sheet.Height * scale;
                var originX = areaX + (areaW - drawW) / 2;
                var originY = areaY + (areaH - drawH) / 2;
                gfx.DrawRectangle(XPens.DimGray, originX, originY, drawW, drawH);
                var contourPen = new XPen(XColor.FromArgb(38, 91, 125), 0.75);
                foreach (var placement in sheet.Placements)
                {
                    var sourceOuter = placement.Part.Contours.OrderByDescending(PolygonArea).FirstOrDefault();
                    if (sourceOuter == null) continue;
                    var minX = sourceOuter.Select(pt => RotateForExport(pt, placement.RotationDegrees).X).Min();
                    var minY = sourceOuter.Select(pt => RotateForExport(pt, placement.RotationDegrees).Y).Min();
                    foreach (var contour in placement.Part.Contours)
                    {
                        var pts = contour.Select(pt =>
                        {
                            var rotated = RotateForExport(pt, placement.RotationDegrees);
                            var px = rotated.X - minX + placement.X;
                            var py = rotated.Y - minY + placement.Y;
                            return new XPoint(originX + px * scale, originY + drawH - py * scale);
                        }).ToList();
                        for (int i = 0; i < pts.Count - 1; i++)
                            gfx.DrawLine(contourPen, pts[i], pts[i + 1]);
                    }
                    gfx.DrawString(placement.Part.Number.ToString(), boldFont, XBrushes.DarkRed,
                        new XRect(originX + (placement.X + placement.Width / 2) * scale - 8,
                                  originY + drawH - (placement.Y + placement.Height / 2) * scale - 7, 20, 14),
                        XStringFormats.TopLeft);
                }

                const double legendX = 585;
                gfx.DrawString("LEGENDA POZICIJA NA OVOM LIMU", boldFont, XBrushes.DarkSlateGray, new XRect(legendX, 78, 225, 20), XStringFormats.TopLeft);
                gfx.DrawLine(XPens.LightGray, legendX, 100, 810, 100);
                gfx.DrawString("ID", boldFont, XBrushes.Black, new XRect(legendX, 106, 25, 16), XStringFormats.TopLeft);
                gfx.DrawString("POZICIJA", boldFont, XBrushes.Black, new XRect(legendX + 32, 106, 140, 16), XStringFormats.TopLeft);
                gfx.DrawString("KOL.", boldFont, XBrushes.Black, new XRect(legendX + 185, 106, 35, 16), XStringFormats.TopLeft);
                var rows = sheet.Placements.GroupBy(p => p.Part.Number).OrderBy(g => g.Key).ToList();
                double rowY = 128;
                foreach (var group in rows)
                {
                    gfx.DrawString(group.Key.ToString(), normalFont, XBrushes.Black, new XRect(legendX, rowY, 25, 15), XStringFormats.TopLeft);
                    gfx.DrawString(group.First().Part.FileName, smallFont, XBrushes.Black, new XRect(legendX + 32, rowY, 145, 15), XStringFormats.TopLeft);
                    gfx.DrawString(group.Count().ToString(), normalFont, XBrushes.Black, new XRect(legendX + 190, rowY, 30, 15), XStringFormats.TopLeft);
                    rowY += 14;
                    if (rowY > 535) break;
                }
                gfx.DrawLine(XPens.LightGray, legendX, 545, 810, 545);
                gfx.DrawString($"Ukupno komada na limu: {sheet.Placements.Count}", boldFont, XBrushes.DarkSlateGray,
                    new XRect(legendX, 550, 225, 18), XStringFormats.TopLeft);
            }
            document.Save(dialog.FileName);
            StatusText.Text = "PDF izvještaj je sačuvan.";
            MessageBox.Show("PDF izvještaj je napravljen. Svaki lim ima svoj crtež i legendu sa količinama na tom limu.", "ASNesting");
        }
        catch (Exception ex)
        {
            MessageBox.Show("Izrada PDF izvještaja nije uspjela: " + ex.Message, "ASNesting", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private static Point RotateForExport(Point p, int angle) => angle switch
    {
        90 => new Point(-p.Y, p.X),
        180 => new Point(-p.X, -p.Y),
        270 => new Point(p.Y, -p.X),
        _ => p
    };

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
    [JsonIgnore]
    public List<List<Point>> Contours { get; set; } = new();
    public string ValidationStatus { get; set; } = "PROVJERA";
    public string ValidationMessage { get; set; } = "";
    [JsonIgnore]
    public ImageSource? PreviewImage { get; set; }
    public string FileSize => Bytes < 1024 * 1024
        ? $"{Bytes / 1024.0:0.0} KB"
        : $"{Bytes / 1024.0 / 1024.0:0.00} MB";

    public DxfPartFile(int number, string fileName, string fullPath, int entityCount, long bytes, string entitySummary, ImageSource? previewImage, double lengthMm, double widthMm, bool hasClosedContour, List<List<Point>> contours)
    {
        Number = number;
        LengthMm = lengthMm;
        WidthMm = widthMm;
        HasClosedContour = hasClosedContour;
        Contours = contours;
        FileName = fileName;
        FullPath = fullPath;
        EntityCount = entityCount;
        Bytes = bytes;
        EntitySummary = entitySummary;
        PreviewImage = previewImage;
    }

    public static ImageSource? CreatePreview(string path, out double lengthMm, out double widthMm, out bool hasClosedContour, out List<List<Point>> contours)
    {
        lengthMm = 0;
        widthMm = 0;
        hasClosedContour = false;
        contours = new List<List<Point>>();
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
                        if (closedValue is bool closed && closed && !points[0].Equals(points[^1]))
                            points.Add(points[0]);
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
            contours = StitchClosedPaths(paths);
            hasClosedContour = contours.Count > 0;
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


    private static List<List<Point>> StitchClosedPaths(List<List<Point>> source)
    {
        const double tolerance = 0.75;
        var pending = source.Where(p => p.Count >= 2).Select(p => new List<Point>(p)).ToList();
        var closed = new List<List<Point>>();
        bool Near(Point a, Point b) => Math.Abs(a.X-b.X) <= tolerance && Math.Abs(a.Y-b.Y) <= tolerance;
        for (int i = pending.Count - 1; i >= 0; i--)
        {
            var p = pending[i];
            if (Near(p[0], p[^1]))
            {
                p[^1] = p[0];
                if (p.Count >= 4) closed.Add(p);
                pending.RemoveAt(i);
            }
        }
        while (pending.Count > 0)
        {
            var chain = pending[0];
            pending.RemoveAt(0);
            bool changed = true;
            while (changed && !Near(chain[0], chain[^1]))
            {
                changed = false;
                for (int i = 0; i < pending.Count; i++)
                {
                    var p = pending[i];
                    if (Near(chain[^1], p[0])) chain.AddRange(p.Skip(1));
                    else if (Near(chain[^1], p[^1])) { p.Reverse(); chain.AddRange(p.Skip(1)); }
                    else if (Near(chain[0], p[^1])) chain.InsertRange(0, p.Take(p.Count-1));
                    else if (Near(chain[0], p[0])) { p.Reverse(); chain.InsertRange(0, p.Take(p.Count-1)); }
                    else continue;
                    pending.RemoveAt(i);
                    changed = true;
                    break;
                }
            }
            if (Near(chain[0], chain[^1]) && chain.Count >= 4)
            {
                chain[^1] = chain[0];
                closed.Add(chain);
            }
        }
        return closed;
    }

    private static List<Point> SampleSplineControlPoints(object spline)
    {
        var controls = new List<Point>();
        var weights = new List<double>();
        var controlProperty = spline.GetType().GetProperty("ControlPoints");
        var value = controlProperty?.GetValue(spline);
        if (value is System.Collections.IEnumerable items)
        {
            foreach (var item in items)
            {
                if (item == null) continue;
                // IxMilia.Dxf exposes each control point as DxfControlPoint.Point + Weight.
                var pointObject = item.GetType().GetProperty("Point")?.GetValue(item) ?? item;
                var x = pointObject.GetType().GetProperty("X")?.GetValue(pointObject);
                var y = pointObject.GetType().GetProperty("Y")?.GetValue(pointObject);
                if (x == null || y == null) continue;
                controls.Add(new Point(
                    Convert.ToDouble(x, System.Globalization.CultureInfo.InvariantCulture),
                    Convert.ToDouble(y, System.Globalization.CultureInfo.InvariantCulture)));
                var weightValue = item.GetType().GetProperty("Weight")?.GetValue(item);
                weights.Add(weightValue == null ? 1.0 : Convert.ToDouble(weightValue, System.Globalization.CultureInfo.InvariantCulture));
            }
        }
        if (controls.Count < 2) return controls;

        var knotValues = new List<double>();
        var knotObject = spline.GetType().GetProperty("KnotValues")?.GetValue(spline);
        if (knotObject is System.Collections.IEnumerable knotItems)
            foreach (var knot in knotItems)
                if (knot != null) knotValues.Add(Convert.ToDouble(knot, System.Globalization.CultureInfo.InvariantCulture));

        var degreeValue = spline.GetType().GetProperty("Degree")?.GetValue(spline)
            ?? spline.GetType().GetProperty("DegreeOfCurve")?.GetValue(spline);
        var degree = degreeValue == null ? 3 : Convert.ToInt32(degreeValue, System.Globalization.CultureInfo.InvariantCulture);
        degree = Math.Clamp(degree, 1, Math.Min(5, controls.Count - 1));

        // Evaluate the rational B-spline using its actual DXF knot vector and weights.
        if (knotValues.Count == controls.Count + degree + 1)
        {
            var n = controls.Count - 1;
            var uStart = knotValues[degree];
            var uEnd = knotValues[n + 1];
            if (uEnd > uStart)
            {
                var sampled = new List<Point>();
                const int sampleCount = 240;
                for (int sample = 0; sample <= sampleCount; sample++)
                {
                    var u = uStart + (uEnd - uStart) * sample / sampleCount;
                    int span;
                    if (sample == sampleCount) span = n;
                    else
                    {
                        span = degree;
                        while (span < n && !(u >= knotValues[span] && u < knotValues[span + 1])) span++;
                    }
                    var d = new double[degree + 1][];
                    for (int j = 0; j <= degree; j++)
                    {
                        int index = span - degree + j;
                        var w = weights[index];
                        d[j] = new[] { controls[index].X * w, controls[index].Y * w, w };
                    }
                    for (int r = 1; r <= degree; r++)
                    for (int j = degree; j >= r; j--)
                    {
                        int index = span - degree + j;
                        var denominator = knotValues[index + degree - r + 1] - knotValues[index];
                        var alpha = Math.Abs(denominator) < 1e-12 ? 0 : (u - knotValues[index]) / denominator;
                        for (int c = 0; c < 3; c++)
                            d[j][c] = (1 - alpha) * d[j - 1][c] + alpha * d[j][c];
                    }
                    var wFinal = Math.Abs(d[degree][2]) < 1e-12 ? 1 : d[degree][2];
                    sampled.Add(new Point(d[degree][0] / wFinal, d[degree][1] / wFinal));
                }
                return sampled;
            }
        }

        // Fallback for DXF splines without a usable knot vector: smooth interpolation
        // through control points, rather than connecting the control polygon as straight lines.
        var fallback = new List<Point>();
        for (int i = 0; i < controls.Count - 1; i++)
        {
            var p0 = controls[Math.Max(0, i - 1)];
            var p1 = controls[i];
            var p2 = controls[i + 1];
            var p3 = controls[Math.Min(controls.Count - 1, i + 2)];
            for (int step = 0; step < 24; step++)
            {
                var t = step / 24.0; var t2 = t * t; var t3 = t2 * t;
                fallback.Add(new Point(
                    0.5 * ((2*p1.X) + (-p0.X+p2.X)*t + (2*p0.X-5*p1.X+4*p2.X-p3.X)*t2 + (-p0.X+3*p1.X-3*p2.X+p3.X)*t3),
                    0.5 * ((2*p1.Y) + (-p0.Y+p2.Y)*t + (2*p0.Y-5*p1.Y+4*p2.Y-p3.Y)*t2 + (-p0.Y+3*p1.Y-3*p2.Y+p3.Y)*t3)));
            }
        }
        fallback.Add(controls[^1]);
        return fallback;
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
