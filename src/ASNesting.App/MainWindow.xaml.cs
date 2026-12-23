using System.Collections.ObjectModel;
using System.IO;
using System.Windows;
using Microsoft.Win32;
using IxMilia.Dxf;
using IxMilia.Dxf.Entities;

namespace ASNesting;

public partial class MainWindow : Window
{
    private readonly ObservableCollection<DxfPartFile> _parts = new();

    public MainWindow()
    {
        InitializeComponent();
        PartsGrid.ItemsSource = _parts;
    }

    private void ImportDxf_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog { Filter = "DXF crteži (*.dxf)|*.dxf", Multiselect = true };
        if (dialog.ShowDialog() != true) return;

        foreach (var path in dialog.FileNames)
        {
            try
            {
                var drawing = DxfFile.Load(path);
                _parts.Add(new DxfPartFile(Path.GetFileName(path), drawing.Entities.Count, new FileInfo(path).Length));
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Ne mogu otvoriti DXF fajl:\n{path}\n\n{ex.Message}", "DXF greška",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }
        StatusText.Text = $"Učitano DXF fajlova: {_parts.Count}.";
    }

    private void RemoveSelected_Click(object sender, RoutedEventArgs e)
    {
        if (PartsGrid.SelectedItem is DxfPartFile selected) _parts.Remove(selected);
        StatusText.Text = $"U listi je {_parts.Count} DXF fajlova.";
    }

    private void SaveList_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new SaveFileDialog { Filter = "ASNesting lista (*.json)|*.json", FileName = "ASNesting_projekat.json" };
        if (dialog.ShowDialog() != true) return;
        var json = System.Text.Json.JsonSerializer.Serialize(_parts, new System.Text.Json.JsonSerializerOptions { WriteIndented = true });
        File.WriteAllText(dialog.FileName, json);
        StatusText.Text = "Lista projekta je sačuvana.";
    }

    private void ExportDxf_Click(object sender, RoutedEventArgs e)
    {
        if (_parts.Count == 0)
        {
            MessageBox.Show("Prvo uvezite barem jedan DXF fajl.", "ASNesting");
            return;
        }

        if (!double.TryParse(SheetWidth.Text, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var width) ||
            !double.TryParse(SheetHeight.Text, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var height) ||
            width <= 0 || height <= 0)
        {
            MessageBox.Show("Unesite ispravne dimenzije lima u milimetrima.", "Neispravne dimenzije");
            return;
        }

        var dialog = new SaveFileDialog { Filter = "DXF crtež (*.dxf)|*.dxf", FileName = "ASNesting_prazan_raspored.dxf" };
        if (dialog.ShowDialog() != true) return;

        // DXF testni izlaz: jasna granica lima na zasebnom sloju.
        // Ne predstavlja automatski raspored dijelova; CAM operater treba isključiti sloj LIM.
        var output = new DxfFile();
        output.Entities.Add(new DxfLine(new DxfPoint(0, 0, 0), new DxfPoint(width, 0, 0)) { Layer = "LIM" });
        output.Entities.Add(new DxfLine(new DxfPoint(width, 0, 0), new DxfPoint(width, height, 0)) { Layer = "LIM" });
        output.Entities.Add(new DxfLine(new DxfPoint(width, height, 0), new DxfPoint(0, height, 0)) { Layer = "LIM" });
        output.Entities.Add(new DxfLine(new DxfPoint(0, height, 0), new DxfPoint(0, 0, 0)) { Layer = "LIM" });
        output.Save(dialog.FileName);
        StatusText.Text = "DXF testni fajl je izvezen (samo granica lima, bez raspoređenih dijelova).";
        MessageBox.Show("Izvezen je DXF sa granicom lima na sloju LIM. Ovo još nije nesting rezultat i ne treba ga slati na rezanje.",
            "DXF testni izvoz", MessageBoxButton.OK, MessageBoxImage.Information);
    }
}

public sealed record DxfPartFile(string FileName, int EntityCount, long Bytes)
{
    public string FileSize => Bytes < 1024 * 1024 ? $"{Bytes / 1024.0:0.0} KB" : $"{Bytes / 1024.0 / 1024.0:0.00} MB";
}
