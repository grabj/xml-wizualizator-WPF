using System;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Xml;
using System.Xml.Xsl;
using Microsoft.Win32;
using System.Text;
using System.Collections.Generic;
using WinForms = System.Windows.Forms; // FolderBrowserDialog
using System.Text.RegularExpressions;

namespace XmlWizualizator
{
    public class BatchPdfRequestEventArgs : EventArgs
    {
        public List<(string Html, string OutputPath)> Items { get; }

        public BatchPdfRequestEventArgs(List<(string Html, string OutputPath)> items)
        {
            Items = items;
        }
    }

    public class MainViewModel : INotifyPropertyChanged
    {
        #region Pola

        private string? _selectedXmlPath;
        private string? _selectedXslPath;
        private string? _transformedOutput;
        private string? _statusMessage;
        private ViewMode _currentViewMode = ViewMode.Html;
        private string _htmlContent = string.Empty;
        private string? _rawXmlContent;
        private string? _rawXslContent;

        public event EventHandler? PrintRequested;
        public event EventHandler? PrintPreviewRequested;
        public event EventHandler<BatchPdfRequestEventArgs>? BatchPdfRequested;
        public event PropertyChangedEventHandler? PropertyChanged;

        #endregion

        #region Konstruktor i Commands

        public MainViewModel()
        {
            XslFiles = new ObservableCollection<string>();
            SelectedXmlPaths = new ObservableCollection<string>();

            LoadXslCommand = new RelayCommand(_ => LoadXslFiles());
            SelectXmlCommand = new RelayCommand(_ => SelectXmlFile());
            SelectMultipleXmlCommand = new RelayCommand(_ => SelectMultipleXmlFiles());
            TransformCommand = new RelayCommand(_ => TransformXml(), _ => CanTransform());
            BatchTransformCommand = new RelayCommand(_ => BatchTransformXml(), _ => CanBatchTransform());
            RemoveXmlFileCommand = new RelayCommand(path => RemoveXmlFile(path as string));
            ClearXmlFilesCommand = new RelayCommand(_ => ClearXmlFiles(), _ => SelectedXmlPaths.Count > 0);
            PrintCommand = new RelayCommand(_ => RequestPrint(), _ => CanPrint());
            PrintPreviewCommand = new RelayCommand(_ => RequestPrintPreview(), _ => CanPrint());
            ExtractBase64AttachmentCommand = new RelayCommand(_ => ExtractBase64Attachment(), _ => CanExtractBase64Attachment());

            LoadXslFiles();
        }

        public RelayCommand LoadXslCommand { get; }
        public RelayCommand SelectXmlCommand { get; }
        public RelayCommand SelectMultipleXmlCommand { get; }
        public RelayCommand TransformCommand { get; }
        public RelayCommand BatchTransformCommand { get; }
        public RelayCommand RemoveXmlFileCommand { get; }
        public RelayCommand ClearXmlFilesCommand { get; }
        public RelayCommand ShowPathCommand { get; }
        public RelayCommand PrintCommand { get; }
        public RelayCommand PrintPreviewCommand { get; }
        public RelayCommand ExtractBase64AttachmentCommand { get; }

        #endregion

        #region Właściwości

        public ObservableCollection<string> XslFiles { get; }
        public ObservableCollection<string> SelectedXmlPaths { get; }

        public string? SelectedXmlPath
        {
            get => _selectedXmlPath;
            set
            {
                if (_selectedXmlPath != value)
                {
                    _selectedXmlPath = value;
                    OnPropertyChanged();
                    StatusMessage = BuildXmlStatusMessage(value);
                }
            }
        }

        public string? SelectedXslPath
        {
            get => _selectedXslPath;
            set
            {
                if (_selectedXslPath != value)
                {
                    _selectedXslPath = value;
                    OnPropertyChanged();
                    StatusMessage = $"Wybrano szablon XSL: {Path.GetFileName(value)}";

                    if (IsXslMode)
                    {
                        LoadRawXsl();
                    }
                }
            }
        }

        public string? TransformedOutput
        {
            get => _transformedOutput;
            set
            {
                if (_transformedOutput != value)
                {
                    _transformedOutput = value;
                    OnPropertyChanged();
                }
            }
        }

        public string? StatusMessage
        {
            get => _statusMessage;
            set
            {
                if (_statusMessage != value)
                {
                    _statusMessage = value;
                    OnPropertyChanged();
                }
            }
        }

        public string HtmlContent
        {
            get => _htmlContent;
            set
            {
                if (_htmlContent != value)
                {
                    _htmlContent = value;
                    OnPropertyChanged();
                }
            }
        }

        public string? RawXmlContent
        {
            get => _rawXmlContent;
            set
            {
                if (_rawXmlContent != value)
                {
                    _rawXmlContent = value;
                    OnPropertyChanged();
                }
            }
        }

        public string? RawXslContent
        {
            get => _rawXslContent;
            set
            {
                if (_rawXslContent != value)
                {
                    _rawXslContent = value;
                    OnPropertyChanged();
                }
            }
        }

        public enum ViewMode
        {
            Html,
            Text,
            RawXml,
            RawXsl
        }

        public ViewMode CurrentViewMode
        {
            get => _currentViewMode;
            set
            {
                if (_currentViewMode != value)
                {
                    _currentViewMode = value;
                    OnPropertyChanged();
                    OnPropertyChanged(nameof(IsTextMode));
                    OnPropertyChanged(nameof(IsHtmlMode));
                    OnPropertyChanged(nameof(IsXmlMode));
                    OnPropertyChanged(nameof(IsXslMode));

                    if (value == ViewMode.RawXml && !string.IsNullOrEmpty(SelectedXmlPath))
                    {
                        LoadRawXml();
                    }
                    else if (value == ViewMode.RawXsl && !string.IsNullOrEmpty(SelectedXslPath))
                    {
                        LoadRawXsl();
                    }
                }
            }
        }

        public bool IsTextMode
        {
            get => CurrentViewMode == ViewMode.Text;
            set { if (value) CurrentViewMode = ViewMode.Text; }
        }

        public bool IsHtmlMode
        {
            get => CurrentViewMode == ViewMode.Html;
            set { if (value) CurrentViewMode = ViewMode.Html; }
        }

        public bool IsXmlMode
        {
            get => CurrentViewMode == ViewMode.RawXml;
            set { if (value) CurrentViewMode = ViewMode.RawXml; }
        }

        public bool IsXslMode
        {
            get => CurrentViewMode == ViewMode.RawXsl;
            set { if (value) CurrentViewMode = ViewMode.RawXsl; }
        }

        #endregion

        #region Metody

        private void LoadXslFiles()
        {
            try
            {
                XslFiles.Clear();

                string baseDir = AppDomain.CurrentDomain.BaseDirectory;
                string projectDir = Directory.GetParent(baseDir)?.Parent?.Parent?.Parent?.FullName ?? baseDir;

                string[] possiblePaths =
                {
                    Path.Combine(baseDir, "Xsls"),
                    Path.Combine(projectDir, "Xsls"),
                    Path.Combine(Directory.GetCurrentDirectory(), "Xsls")
                };

                string? xslsPath = null;
                foreach (var path in possiblePaths)
                {
                    if (Directory.Exists(path))
                    {
                        xslsPath = path;
                        break;
                    }
                }

                if (xslsPath == null)
                {
                    xslsPath = possiblePaths[0];
                    Directory.CreateDirectory(xslsPath);
                    StatusMessage = $"Utworzono folder: {xslsPath}. Dodaj tam pliki .xsl lub .xslt";

                    System.Windows.MessageBox.Show(
                        $"Folder Xsls nie istniał i został utworzony w:{Environment.NewLine}{xslsPath}{Environment.NewLine}{Environment.NewLine}" +
                        "Umieść tam pliki XSL/XSLT.",
                        "Informacja",
                        MessageBoxButton.OK,
                        MessageBoxImage.Information);
                    return;
                }

                var xslFiles = Directory.GetFiles(xslsPath, "*.xsl", SearchOption.TopDirectoryOnly)
                    .Concat(Directory.GetFiles(xslsPath, "*.xslt", SearchOption.TopDirectoryOnly))
                    .OrderBy(f => Path.GetFileName(f))
                    .ToList();

                foreach (var file in xslFiles)
                {
                    XslFiles.Add(file);
                }

                if (XslFiles.Count == 0)
                {
                    StatusMessage = $"Nie znaleziono plików XSL w: {xslsPath}";
                    System.Windows.MessageBox.Show(
                        $"Folder Xsls istnieje, ale jest pusty:{Environment.NewLine}{xslsPath}{Environment.NewLine}{Environment.NewLine}" +
                        "Dodaj pliki .xsl lub .xslt do tego folderu.",
                        "Brak plików XSL",
                        MessageBoxButton.OK,
                        MessageBoxImage.Warning);
                }
                else
                {
                    StatusMessage = $"Załadowano {XslFiles.Count} plików XSL z: {xslsPath}";
                }
            }
            catch (Exception ex)
            {
                StatusMessage = $"Błąd ładowania plików XSL: {ex.Message}";
                System.Windows.MessageBox.Show(
                    $"Wystąpił błąd podczas ładowania plików XSL:{Environment.NewLine}{Environment.NewLine}" +
                    $"{ex.Message}",
                    "Błąd",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
            }
        }

        private void SelectXmlFile()
        {
            var openFileDialog = new Microsoft.Win32.OpenFileDialog
            {
                Filter = "Pliki XML (*.xml)|*.xml|Wszystkie pliki (*.*)|*.*",
                Title = "Wybierz plik XML"
            };

            if (openFileDialog.ShowDialog() == true)
            {
                SelectedXmlPath = openFileDialog.FileName;
                if (IsXmlMode)
                {
                    LoadRawXml();
                }
            }
        }

        private void SelectMultipleXmlFiles()
        {
            var openFileDialog = new Microsoft.Win32.OpenFileDialog
            {
                Filter = "Pliki XML (*.xml)|*.xml|Wszystkie pliki (*.*)|*.*",
                Title = "Wybierz pliki XML do masowej transformacji",
                Multiselect = true
            };

            if (openFileDialog.ShowDialog() == true)
            {
                foreach (var file in openFileDialog.FileNames)
                {
                    if (!SelectedXmlPaths.Contains(file))
                    {
                        SelectedXmlPaths.Add(file);
                    }
                }

                StatusMessage = $"Wybrano {SelectedXmlPaths.Count} plików XML do transformacji";
            }
        }

        private void RemoveXmlFile(string? path)
        {
            if (path != null && SelectedXmlPaths.Contains(path))
            {
                SelectedXmlPaths.Remove(path);
                StatusMessage = $"Usunięto plik. Pozostało {SelectedXmlPaths.Count} plików XML";
            }
        }

        private void ClearXmlFiles()
        {
            SelectedXmlPaths.Clear();
            StatusMessage = "Wyczyszczono listę plików XML";
        }

        private bool CanBatchTransform()
        {
            return SelectedXmlPaths.Count > 0 &&
                   !string.IsNullOrEmpty(SelectedXslPath) &&
                   File.Exists(SelectedXslPath);
        }

        /// <summary>
        /// Przygotowuje zawartości HTML dla wszystkich wybranych XML i emituje zdarzenie z listą (HTML, outputPdfPath).
        /// Nie zapisuje plików HTML.
        /// </summary>
        private void BatchTransformXml()
        {
            try
            {
                // Wybór folderu docelowego
                using var folderDialog = new WinForms.FolderBrowserDialog
                {
                    Description = "Wybierz folder docelowy na pliki PDF",
                    UseDescriptionForTitle = true,
                    ShowNewFolderButton = true
                };

                var dialogResult = folderDialog.ShowDialog();
                if (dialogResult != WinForms.DialogResult.OK || string.IsNullOrEmpty(folderDialog.SelectedPath))
                    return;

                string outputDir = folderDialog.SelectedPath;

                var xslTransform = new XslCompiledTransform();
                var xsltSettings = new XsltSettings(enableDocumentFunction: true, enableScript: true);
                xslTransform.Load(SelectedXslPath!, xsltSettings, new XmlUrlResolver());

                var items = new List<(string Html, string OutputPath)>();
                int errorCount = 0;
                var errors = new StringBuilder();

                foreach (var xmlPath in SelectedXmlPaths)
                {
                    try
                    {
                        using var stringWriter = new StringWriter();
                        using var xmlWriter = XmlWriter.Create(stringWriter, new XmlWriterSettings
                        {
                            Indent = true,
                            OmitXmlDeclaration = false,
                            Encoding = Encoding.UTF8
                        });

                        xslTransform.Transform(xmlPath, xmlWriter);
                        var transformedContent = stringWriter.ToString();

                        // Wstaw disclaimer wewnątrz <main> jeśli istnieje, w przeciwnym razie przed </body>
                        if (transformedContent.Contains("</main>", StringComparison.OrdinalIgnoreCase))
                        {
                            int mainCloseIndex = transformedContent.LastIndexOf("</main>", StringComparison.OrdinalIgnoreCase);
                            transformedContent = transformedContent.Insert(mainCloseIndex, DisclaimerHtml);
                        }
                        else if (transformedContent.Contains("</body>", StringComparison.OrdinalIgnoreCase))
                        {
                            int bodyCloseIndex = transformedContent.LastIndexOf("</body>", StringComparison.OrdinalIgnoreCase);
                            transformedContent = transformedContent.Insert(bodyCloseIndex, DisclaimerHtml);
                        }
                        else
                        {
                            transformedContent += DisclaimerHtml;
                        }

                        string outputFileName = Path.GetFileNameWithoutExtension(xmlPath) + ".pdf";
                        string outputPath = Path.Combine(outputDir, outputFileName);

                        items.Add((transformedContent, outputPath));
                    }
                    catch (Exception ex)
                    {
                        errorCount++;
                        errors.AppendLine($"  • {Path.GetFileName(xmlPath)}: {ex.Message}");
                    }
                }

                if (items.Count == 0)
                {
                    StatusMessage = $"Brak poprawnych elementów do konwersji. Błędy: {errorCount}";
                    System.Windows.MessageBox.Show($"Nie udało się przygotować żadnego dokumentu do konwersji. Szczegóły:{Environment.NewLine}{errors}",
                        "Błąd", MessageBoxButton.OK, MessageBoxImage.Error);
                    return;
                }

                // Wyemituj zdarzenie — MainWindow przeprowadzi render i zapis PDF
                BatchPdfRequested?.Invoke(this, new BatchPdfRequestEventArgs(items));

                StatusMessage = $"Przygotowano {items.Count} dokumentów do konwersji. Konwersja uruchomiona w UI.";
            }
            catch (Exception ex)
            {
                StatusMessage = $"Błąd masowej transformacji: {ex.Message}";
                System.Windows.MessageBox.Show(
                    $"Błąd podczas przygotowywania masowej transformacji:{Environment.NewLine}{Environment.NewLine}{ex.Message}",
                    "Błąd",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
            }
        }

        private void LoadRawXml()
        {
            try
            {
                if (!string.IsNullOrEmpty(SelectedXmlPath) && File.Exists(SelectedXmlPath))
                {
                    var xmlDoc = new XmlDocument();
                    xmlDoc.Load(SelectedXmlPath);

                    using var stringWriter = new StringWriter();
                    using var xmlWriter = XmlWriter.Create(stringWriter, new XmlWriterSettings
                    {
                        Indent = true,
                        IndentChars = "  ",
                        NewLineChars = "\r\n",
                        NewLineHandling = NewLineHandling.Replace,
                        Encoding = Encoding.UTF8
                    });

                    xmlDoc.Save(xmlWriter);
                    RawXmlContent = stringWriter.ToString();
                    StatusMessage = $"Załadowano surowy XML: {Path.GetFileName(SelectedXmlPath)}";
                }
            }
            catch (Exception ex)
            {
                RawXmlContent = $"Błąd wczytywania XML:\n{ex.Message}";
                StatusMessage = $"Błąd wczytywania XML: {ex.Message}";
            }
        }

        private void LoadRawXsl()
        {
            try
            {
                if (!string.IsNullOrEmpty(SelectedXslPath) && File.Exists(SelectedXslPath))
                {
                    var xmlDoc = new XmlDocument();
                    xmlDoc.Load(SelectedXslPath);

                    using var stringWriter = new StringWriter();
                    using var xmlWriter = XmlWriter.Create(stringWriter, new XmlWriterSettings
                    {
                        Indent = true,
                        IndentChars = "  ",
                        NewLineChars = "\r\n",
                        NewLineHandling = NewLineHandling.Replace,
                        Encoding = Encoding.UTF8
                    });

                    xmlDoc.Save(xmlWriter);
                    RawXslContent = stringWriter.ToString();
                    StatusMessage = $"Załadowano surowy XSL: {Path.GetFileName(SelectedXslPath)}";
                }
            }
            catch (Exception ex)
            {
                RawXslContent = $"Błąd wczytywania XSL:\n{ex.Message}";
                StatusMessage = $"Błąd wczytywania XSL: {ex.Message}";
            }
        }

        private bool CanTransform()
        {
            return !string.IsNullOrEmpty(SelectedXmlPath) &&
                   !string.IsNullOrEmpty(SelectedXslPath) &&
                   File.Exists(SelectedXmlPath) &&
                   File.Exists(SelectedXslPath);
        }

        private void TransformXml()
        {
            try
            {
                StatusMessage = "Przetwarzanie...";

                var xslTransform = new XslCompiledTransform();

                var settings = new XsltSettings(enableDocumentFunction: true, enableScript: true);
                xslTransform.Load(SelectedXslPath!, settings, new XmlUrlResolver());

                using var stringWriter = new StringWriter();
                using var xmlWriter = XmlWriter.Create(stringWriter, new XmlWriterSettings
                {
                    Indent = true,
                    OmitXmlDeclaration = false,
                    Encoding = Encoding.UTF8
                });

                xslTransform.Transform(SelectedXmlPath!, xmlWriter);

                var transformedContent = stringWriter.ToString();

                // Wstaw disclaimer wewnątrz <main> jeśli istnieje, w przeciwnym razie przed </body>
                if (transformedContent.Contains("</main>", StringComparison.OrdinalIgnoreCase))
                {
                    int mainCloseIndex = transformedContent.LastIndexOf("</main>", StringComparison.OrdinalIgnoreCase);
                    transformedContent = transformedContent.Insert(mainCloseIndex, DisclaimerHtml);
                }
                else if (transformedContent.Contains("</body>", StringComparison.OrdinalIgnoreCase))
                {
                    int bodyCloseIndex = transformedContent.LastIndexOf("</body>", StringComparison.OrdinalIgnoreCase);
                    transformedContent = transformedContent.Insert(bodyCloseIndex, DisclaimerHtml);
                }
                else
                {
                    transformedContent += DisclaimerHtml;
                }

                TransformedOutput = transformedContent;
                HtmlContent = TransformedOutput;

                StatusMessage = $"Transformacja zakończona pomyślnie. Rozmiar wyniku: {TransformedOutput.Length} znaków";
            }
            catch (Exception ex)
            {
                StatusMessage = $"Błąd transformacji: {ex.Message}";
                TransformedOutput = $"=== BŁĄD TRANSFORMACJI ===\n{Environment.NewLine}{Environment.NewLine}" +
                                   $"{ex.Message}{Environment.NewLine}{Environment.NewLine}" +
                                   $"Stack Trace:{Environment.NewLine}{ex.StackTrace}";

                System.Windows.MessageBox.Show(
                    $"Błąd podczas transformacji XML:{Environment.NewLine}{Environment.NewLine}{ex.Message}",
                    "Błąd transformacji",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
            }
        }

        private bool CanPrint()
        {
            return !string.IsNullOrEmpty(TransformedOutput) && IsHtmlMode;
        }

        private void RequestPrint()
        {
            StatusMessage = "Przygotowywanie wydruku...";
            PrintRequested?.Invoke(this, EventArgs.Empty);
        }

        private void RequestPrintPreview()
        {
            StatusMessage = "Otwieranie podglądu wydruku...";
            PrintPreviewRequested?.Invoke(this, EventArgs.Empty);
        }

        protected virtual void OnPropertyChanged([CallerMemberName] string? propertyName = null)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }

        public void LoadXmlFromPath(string path)
        {
            SelectedXmlPath = path;
            StatusMessage = BuildXmlStatusMessage(path, "Załadowano nowy");
            if (IsXmlMode)
            {
                LoadRawXml();
            }
        }

        private string BuildXmlStatusMessage(string? fileName, string action = "Wybrano") =>
            string.IsNullOrEmpty(SelectedXslPath)
                ? $"{action} plik XML: {Path.GetFileName(fileName)}. Wybierz szablon XSL, a następnie kliknij Transformuj."
                : $"{action} plik XML: {Path.GetFileName(fileName)}. Jeśli wybrano odpowiedni szablon XSL, kliknij Transformuj.";
        #endregion

        private const string DisclaimerHtml = @"
<div style=""clear: both; height: 0; font-size: 0; line-height: 0;""></div>
<div style=""margin-top: 1em; padding: 1em; border-top: 1px solid #aaa; font-size: 0.8em; text-align: center; clear: both; color: #242424;"">
    <strong>Uwaga</strong><br/>
    Wizualizacja nie reprezentuje przesłanego dokumentu. Jest jedynie wizualną reprezentacją treści zawartej w dokumencie, która nie zawiera żadnych podpisów, ani informacji o podpisach.
</div>";

        private bool CanExtractBase64Attachment()
        {
            return !string.IsNullOrWhiteSpace(SelectedXmlPath) && File.Exists(SelectedXmlPath);
        }

        private void ExtractBase64Attachment()
        {
            if (!CanExtractBase64Attachment() || string.IsNullOrWhiteSpace(SelectedXmlPath))
            {
                StatusMessage = "Najpierw wybierz poprawny plik XML.";
                return;
            }

            try
            {
                string xmlContent = File.ReadAllText(SelectedXmlPath);
                var candidates = FindBase64Candidates(xmlContent);

                if (candidates.Count == 0)
                {
                    StatusMessage = "Nie znaleziono fragmentów base64 do zdekodowania.";
                    System.Windows.MessageBox.Show("Nie znaleziono fragmentów base64 do zdekodowania.", "Informacja", MessageBoxButton.OK, MessageBoxImage.Information);
                    return;
                }

                string outputDir = Path.GetDirectoryName(SelectedXmlPath)!;
                string xmlBaseName = BuildSafeBaseNameFromXmlPath(SelectedXmlPath);

                int saved = 0;
                int failed = 0;
                var savedFiles = new List<string>();

                for (int i = 0; i < candidates.Count; i++)
                {
                    var candidate = candidates[i];

                    if (!TryDecodeBase64(candidate.Base64Data, out var bytes) || bytes.Length == 0)
                    {
                        failed++;
                        continue;
                    }

                    var ext = DetectFileExtension(bytes);
                    var proposedName = BuildOutputFileName(candidate.FileNameHint, xmlBaseName, saved + 1, ext);
                    var outputPath = GetUniquePath(Path.Combine(outputDir, proposedName));

                    File.WriteAllBytes(outputPath, bytes);
                    saved++;
                    savedFiles.Add(outputPath);
                }

                if (saved == 0)
                {
                    StatusMessage = "Znaleziono dane, ale nie udało się ich zdekodować.";
                    System.Windows.MessageBox.Show("Znaleziono dane, ale nie udało się ich zdekodować.", "Błąd", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }

                StatusMessage = $"Zapisano {saved} plik(ów) załączonych do XML. Nieudane zapisy: {failed}.";
                System.Windows.MessageBox.Show(
                    $"Zapisano {saved} plik(ów) załączonych do pliku XML w folderze {Path.GetDirectoryName(SelectedXmlPath)}.",
                    "Ekstrakcja zakończona",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                StatusMessage = $"Błąd ekstrakcji base64: {ex.Message}";
                System.Windows.MessageBox.Show($"Błąd ekstrakcji base64:\n\n{ex.Message}", "Błąd", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private List<(string Base64Data, string? FileNameHint)> FindBase64Candidates(string xmlContent)
        {
            var result = new List<(string Base64Data, string? FileNameHint)>();

            // 1) Próba przez XML (oznaczone i nieoznaczone, ale długie)
            try
            {
                var doc = new XmlDocument();
                doc.LoadXml(xmlContent);

                var nodes = doc.GetElementsByTagName("*").Cast<XmlElement>();
                foreach (var el in nodes)
                {
                    var localName = el.LocalName;

                    if (IsInsideXmlDigitalSignature(el))
                    {
                        continue;
                    }

                    // typowe pola podpisów/certyfikatów - pomijamy
                    if (localName.Equals("DigestValue", StringComparison.OrdinalIgnoreCase) ||
                        localName.Equals("SignatureValue", StringComparison.OrdinalIgnoreCase) ||
                        localName.Equals("X509Certificate", StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }

                    string text = (el.InnerText ?? string.Empty).Trim();
                    if (text.Length < 120)
                        continue;

                    bool hasBase64Hint = el.Attributes.Cast<XmlAttribute>().Any(a =>
                        a.Value.Contains("base64", StringComparison.OrdinalIgnoreCase) ||
                        a.Name.Contains("kodowanie", StringComparison.OrdinalIgnoreCase) ||
                        a.Name.Contains("encoding", StringComparison.OrdinalIgnoreCase));

                    if (!hasBase64Hint && !LooksLikeBase64(text))
                        continue;

                    string? fileNameHint = GetFileNameHintFromElementOrAncestors(el);
                    result.Add((text, fileNameHint));
                }
            }
            catch
            {
                // celowo: plik może być "zepsuty", wtedy fallback regex poniżej
            }

            // 2) Fallback regex (gdy XML uszkodzony lub brak oznaczeń)
            if (result.Count == 0)
            {
                var regex = new Regex(@"(?<![A-Za-z0-9+/=])(?:[A-Za-z0-9+/]{4}){40,}(?:[A-Za-z0-9+/]{2}==|[A-Za-z0-9+/]{3}=)?(?![A-Zazez0-9+/=])",
                    RegexOptions.Compiled | RegexOptions.Singleline);

                var xmlWithoutSignatures = RemoveXmlSignatureBlocks(xmlContent);

                foreach (Match m in regex.Matches(xmlWithoutSignatures))
                {
                    if (m.Success && m.Value.Length >= 160)
                    {
                        result.Add((m.Value, null));
                    }
                }
            }

            // deduplikacja prostym kluczem
            return result
                .GroupBy(x => NormalizeBase64(x.Base64Data))
                .Select(g => g.First())
                .ToList();
        }

        private static string? GetFileNameHintFromElementOrAncestors(XmlElement element)
        {
            XmlNode? node = element;

            while (node is XmlElement current)
            {
                var attr = current.Attributes.Cast<XmlAttribute>()
                    .FirstOrDefault(a =>
                        a.Name.Contains("nazwaPliku", StringComparison.OrdinalIgnoreCase) ||
                        a.Name.Contains("filename", StringComparison.OrdinalIgnoreCase) ||
                        a.Name.Contains("fileName", StringComparison.OrdinalIgnoreCase) ||
                        a.Name.Equals("name", StringComparison.OrdinalIgnoreCase));

                if (attr != null && !string.IsNullOrWhiteSpace(attr.Value))
                {
                    // Gdyby trafiła się pełna ścieżka, zostaw samą nazwę pliku.
                    return Path.GetFileName(attr.Value.Trim());
                }

                node = current.ParentNode;
            }

            return null;
        }

        private static bool LooksLikeBase64(string value)
        {
            var normalized = NormalizeBase64(value);
            if (normalized.Length < 120)
                return false;

            if (!Regex.IsMatch(normalized, @"^[A-Za-z0-9+/]+={0,2}$"))
                return false;

            // Base64 zazwyczaj ma długość podzielną przez 4 (lub da się dopad-ować)
            return normalized.Length % 4 == 0 || normalized.Length % 4 == 2 || normalized.Length % 4 == 3;
        }

        private static bool TryDecodeBase64(string value, out byte[] bytes)
        {
            bytes = Array.Empty<byte>();
            var normalized = NormalizeBase64(value);
            if (string.IsNullOrEmpty(normalized))
                return false;

            int mod = normalized.Length % 4;
            if (mod != 0)
            {
                normalized = normalized.PadRight(normalized.Length + (4 - mod), '=');
            }

            try
            {
                bytes = Convert.FromBase64String(normalized);
                return bytes.Length > 0;
            }
            catch
            {
                return false;
            }
        }

        private static string NormalizeBase64(string value)
        {
            return Regex.Replace(value ?? string.Empty, @"\s+", string.Empty);
        }

        private static string DetectFileExtension(byte[] bytes)
        {
            if (bytes.Length >= 4 &&
                bytes[0] == 0x25 && bytes[1] == 0x50 && bytes[2] == 0x44 && bytes[3] == 0x46) return ".pdf"; // %PDF
            if (bytes.Length >= 3 &&
                bytes[0] == 0xFF && bytes[1] == 0xD8 && bytes[2] == 0xFF) return ".jpg";
            if (bytes.Length >= 8 &&
                bytes[0] == 0x89 && bytes[1] == 0x50 && bytes[2] == 0x4E && bytes[3] == 0x47) return ".png";
            if (bytes.Length >= 6 &&
                bytes[0] == 0x47 && bytes[1] == 0x49 && bytes[2] == 0x46) return ".gif";
            if (bytes.Length >= 4 &&
                bytes[0] == 0x50 && bytes[1] == 0x4B && bytes[2] == 0x03 && bytes[3] == 0x04) return ".zip";

            return ".bin";
        }

        private static string BuildOutputFileName(string? hint, string xmlBaseName, int index, string extension)
        {
            string name = string.IsNullOrWhiteSpace(hint)
                ? $"{xmlBaseName}_zalacznik_{index}"
                : hint.Trim();

            foreach (var c in Path.GetInvalidFileNameChars())
            {
                name = name.Replace(c, '_');
            }

            if (string.IsNullOrWhiteSpace(Path.GetExtension(name)))
            {
                name += extension;
            }

            return name;
        }
        private static string BuildSafeBaseNameFromXmlPath(string xmlPath)
        {
            // np. "Scan_20261128_160527-sig.jpg.xml" -> "Scan_20261128_160527-sig.jpg"
            string baseName = Path.GetFileNameWithoutExtension(xmlPath);

            // Zamień wszystkie kropki w nazwie bazowej na "_"
            // wynik: "Scan_20261128_160527-sig_jpg"
            baseName = baseName.Replace('.', '_');

            // Dodatkowe zabezpieczenie na niedozwolone znaki
            foreach (var c in Path.GetInvalidFileNameChars())
            {
                baseName = baseName.Replace(c, '_');
            }

            return baseName;
        }

        private static string GetUniquePath(string path)
        {
            if (!File.Exists(path))
                return path;

            string dir = Path.GetDirectoryName(path)!;
            string file = Path.GetFileNameWithoutExtension(path);
            string ext = Path.GetExtension(path);

            int i = 1;
            while (true)
            {
                string candidate = Path.Combine(dir, $"{file} ({i}){ext}");
                if (!File.Exists(candidate))
                    return candidate;
                i++;
            }
        }

        private static bool IsInsideXmlDigitalSignature(XmlElement element)
        {
            XmlNode? node = element;
            while (node is XmlElement current)
            {
                // ds:Signature lub Signature z namespace xmldsig
                if (current.LocalName.Equals("Signature", StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }

                node = current.ParentNode;
            }

            return false;
        }

        private static string RemoveXmlSignatureBlocks(string xmlContent)
        {
            if (string.IsNullOrWhiteSpace(xmlContent))
                return xmlContent;

            // Usuwa <Signature>...</Signature> niezależnie od prefixu (np. ds:Signature)
            return Regex.Replace(
                xmlContent,
                @"<(?:(?:\w+):)?Signature\b[^>]*>.*?</(?:(?:\w+):)?Signature>",
                string.Empty,
                RegexOptions.IgnoreCase | RegexOptions.Singleline);
        }
    }
}