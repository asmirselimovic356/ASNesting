using System.Collections.ObjectModel;
using System.IO;
using System.Text.Json;
using System.Windows;
using Microsoft.Win32;
using IxMilia.Dxf;

namespace ASNesting;

public partial class MainWindow : Window
{
    private readonly ObservableCollection<DxfPartFile> _parts = new();

    public MainWindow()
    {
        InitializeComponent();
        PartsGrid.ItemsSource = _parts;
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

                    _parts.Add(new DxfPartFile(
                        Path.GetFileNameWithoutExtension(fullPath),
                        fullPath,
                        summary.Count,
                        info.Length,
                        summary.Types));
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
            Version = 1,
            Created = DateTimeOffset.Now,
            Parts = _parts
        };
        File.WriteAllText(dialog.FileName,
            JsonSerializer.Serialize(project, new JsonSerializerOptions { WriteIndented = true }));
        StatusText.Text = "Projekat je sačuvan.";
    }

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
    }
}

public sealed class DxfPartFile
{
    public string FileName { get; set; }
    public string FullPath { get; set; }
    public int EntityCount { get; set; }
    public long Bytes { get; set; }
    public string EntitySummary { get; set; }
    public int Quantity { get; set; } = 1;
    public string FileSize => Bytes < 1024 * 1024
        ? $"{Bytes / 1024.0:0.0} KB"
        : $"{Bytes / 1024.0 / 1024.0:0.00} MB";

    public DxfPartFile(string fileName, string fullPath, int entityCount, long bytes, string entitySummary)
    {
        FileName = fileName;
        FullPath = fullPath;
        EntityCount = entityCount;
        Bytes = bytes;
        EntitySummary = entitySummary;
    }
}
