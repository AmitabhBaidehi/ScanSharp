using ScanSharp.Core.Models;
using ScanSharp.Core.Report;
using ScanSharp.Core.Services;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using System.Windows.Input;

namespace ScanSharp.UI.ViewModels
{
    public class DocumentGenerationViewModel : INotifyPropertyChanged
    {
        private readonly SolutionModel _solution;
        private readonly IDesignExtractorService _designExtractorService;
        private readonly ICodebaseInsightsService _insightsService;
        private readonly IDiagramGeneratorService _diagramGeneratorService;
        private readonly ReadmeGenerator _readmeGenerator;
        private readonly HldGenerator _hldGenerator;
        private readonly LldGenerator _lldGenerator;

        private CancellationTokenSource _cts;
        private CancellationTokenSource _previewCts;
        private SolutionDesignModel _designModel;
        private CodebaseInsightsModel _insightsModel;

        private string _outputDirectory;
        private bool _isGenerating;
        private bool _isPreviewLoading;
        private bool _isDiagramBusy;
        private string _statusMessage = "Ready to generate design documentation from source structure.";
        private double _progress;
        private DocumentType _selectedDocumentType = DocumentType.Readme;
        private DocumentFormat _selectedFormat = DocumentFormat.Markdown;
        private string _markdownPreview = string.Empty;
        private string _insightSummary = string.Empty;
        private string _architectureSummary = string.Empty;
        private string _diagramErrorMessage = string.Empty;
        private double _diagramZoom = 1.0;
        private DiagramPreviewItem _selectedDiagram;

        public DocumentGenerationViewModel(SolutionModel solution)
            : this(solution, new DesignExtractorService(), new CodebaseInsightsService(), new DiagramGeneratorService())
        {
        }

        public DocumentGenerationViewModel(SolutionModel solution, IDesignExtractorService designExtractorService, ICodebaseInsightsService insightsService, IDiagramGeneratorService diagramGeneratorService)
        {
            _solution = solution ?? throw new ArgumentNullException(nameof(solution));
            _designExtractorService = designExtractorService ?? throw new ArgumentNullException(nameof(designExtractorService));
            _insightsService = insightsService ?? throw new ArgumentNullException(nameof(insightsService));
            _diagramGeneratorService = diagramGeneratorService ?? throw new ArgumentNullException(nameof(diagramGeneratorService));
            _readmeGenerator = new ReadmeGenerator(_insightsService, _diagramGeneratorService);
            _hldGenerator = new HldGenerator(_insightsService, _diagramGeneratorService);
            _lldGenerator = new LldGenerator(_diagramGeneratorService);

            if (!string.IsNullOrWhiteSpace(solution.SolutionPath))
            {
                OutputDirectory = Path.GetDirectoryName(solution.SolutionPath);
            }

            DocumentTypes = Enum.GetValues(typeof(DocumentType));
            Formats = Enum.GetValues(typeof(DocumentFormat));
            GeneratedFiles = new ObservableCollection<string>();
            DiagramItems = new ObservableCollection<DiagramPreviewItem>();

            GenerateCommand = new RelayCommand(_ => RaiseGenerateRequested(), _ => !IsGenerating);
            BrowseOutputDirectoryCommand = new RelayCommand(_ => BrowseFolder(), _ => !IsGenerating);
            OpenOutputDirectoryCommand = new RelayCommand(_ => OpenFolder(), _ => !IsGenerating && !string.IsNullOrWhiteSpace(OutputDirectory) && Directory.Exists(OutputDirectory));
            CancelCommand = new RelayCommand(_ => Cancel(), _ => IsGenerating || IsPreviewLoading || IsDiagramBusy);
            ExportSvgCommand = new RelayCommand(_ => ExportSvgRequested?.Invoke(this, EventArgs.Empty), _ => HasDiagram && !IsPreviewLoading);
            ExportPngCommand = new RelayCommand(_ => ExportPngRequested?.Invoke(this, EventArgs.Empty), _ => HasDiagram && !IsPreviewLoading);
            FullscreenDiagramCommand = new RelayCommand(_ => FullscreenDiagramRequested?.Invoke(this, EventArgs.Empty), _ => HasDiagram);
            ZoomInCommand = new RelayCommand(_ => DiagramZoom += 0.15d, _ => HasDiagram);
            ZoomOutCommand = new RelayCommand(_ => DiagramZoom -= 0.15d, _ => HasDiagram && DiagramZoom > 0.45d);
            ResetZoomCommand = new RelayCommand(_ => DiagramZoom = 1d, _ => HasDiagram);

            RefreshPreviewAsync();
        }

        public IEnumerable DocumentTypes { get; }
        public IEnumerable Formats { get; }
        public ObservableCollection<string> GeneratedFiles { get; }
        public ObservableCollection<DiagramPreviewItem> DiagramItems { get; }

        public string OutputDirectory
        {
            get { return _outputDirectory; }
            set { _outputDirectory = value; OnPropertyChanged(); }
        }

        public DocumentType SelectedDocumentType
        {
            get { return _selectedDocumentType; }
            set
            {
                _selectedDocumentType = value;
                OnPropertyChanged();
                RefreshPreviewAsync();
            }
        }

        public DocumentFormat SelectedFormat
        {
            get { return _selectedFormat; }
            set { _selectedFormat = value; OnPropertyChanged(); }
        }

        public bool IsGenerating
        {
            get { return _isGenerating; }
            set { _isGenerating = value; OnPropertyChanged(); }
        }

        public bool IsPreviewLoading
        {
            get { return _isPreviewLoading; }
            set { _isPreviewLoading = value; OnPropertyChanged(); }
        }

        public bool IsDiagramBusy
        {
            get { return _isDiagramBusy; }
            set { _isDiagramBusy = value; OnPropertyChanged(); }
        }

        public bool HasDiagram => SelectedDiagram != null && !string.IsNullOrWhiteSpace(SelectedDiagram.MermaidText);
        public bool HasDiagramError => !string.IsNullOrWhiteSpace(DiagramErrorMessage);

        public string StatusMessage
        {
            get { return _statusMessage; }
            set { _statusMessage = value; OnPropertyChanged(); }
        }

        public double Progress
        {
            get { return _progress; }
            set { _progress = value; OnPropertyChanged(); }
        }

        public string MarkdownPreview
        {
            get { return _markdownPreview; }
            set { _markdownPreview = value; OnPropertyChanged(); }
        }

        public string InsightSummary
        {
            get { return _insightSummary; }
            set { _insightSummary = value; OnPropertyChanged(); }
        }

        public string ArchitectureSummary
        {
            get { return _architectureSummary; }
            set { _architectureSummary = value; OnPropertyChanged(); }
        }

        public string DiagramErrorMessage
        {
            get { return _diagramErrorMessage; }
            set
            {
                _diagramErrorMessage = value ?? string.Empty;
                OnPropertyChanged();
                OnPropertyChanged(nameof(HasDiagramError));
            }
        }

        public double DiagramZoom
        {
            get { return _diagramZoom; }
            set
            {
                var boundedValue = Math.Max(0.4d, Math.Min(2.5d, value));
                if (Math.Abs(_diagramZoom - boundedValue) < 0.001d)
                {
                    return;
                }

                _diagramZoom = boundedValue;
                OnPropertyChanged();
                DiagramZoomChanged?.Invoke(this, EventArgs.Empty);
            }
        }

        public DiagramPreviewItem SelectedDiagram
        {
            get { return _selectedDiagram; }
            set
            {
                _selectedDiagram = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(HasDiagram));
                DiagramErrorMessage = string.Empty;
                DiagramRenderRequested?.Invoke(this, EventArgs.Empty);
            }
        }

        public ICommand GenerateCommand { get; }
        public ICommand BrowseOutputDirectoryCommand { get; }
        public ICommand OpenOutputDirectoryCommand { get; }
        public ICommand CancelCommand { get; }
        public ICommand ExportSvgCommand { get; }
        public ICommand ExportPngCommand { get; }
        public ICommand FullscreenDiagramCommand { get; }
        public ICommand ZoomInCommand { get; }
        public ICommand ZoomOutCommand { get; }
        public ICommand ResetZoomCommand { get; }

        public event EventHandler DiagramRenderRequested;
        public event EventHandler DiagramZoomChanged;
        public event EventHandler ExportSvgRequested;
        public event EventHandler ExportPngRequested;
        public event EventHandler FullscreenDiagramRequested;
        public event EventHandler GenerateRequested;
        public event PropertyChangedEventHandler PropertyChanged;

        public void SetDiagramBusy(bool isBusy)
        {
            IsDiagramBusy = isBusy;
        }

        public void SetDiagramError(string message)
        {
            DiagramErrorMessage = message;
        }

        private async void RefreshPreviewAsync()
        {
            _previewCts?.Cancel();
            var previewCts = new CancellationTokenSource();
            _previewCts = previewCts;
            IsPreviewLoading = true;
            DiagramErrorMessage = string.Empty;

            try
            {
                if (_designModel == null)
                {
                    _designModel = await _designExtractorService.ExtractAsync(_solution, previewCts.Token);
                }

                if (_insightsModel == null)
                {
                    _insightsModel = _insightsService.Generate(_designModel);
                }

                previewCts.Token.ThrowIfCancellationRequested();

                var preview = await Task.Run(() => GenerateMarkdownPreview(_designModel), previewCts.Token);
                var diagrams = await Task.Run(() => BuildDiagramItems(_designModel, _insightsModel), previewCts.Token);
                var insightSummary = BuildInsightSummary(_insightsModel);

                if (previewCts.IsCancellationRequested)
                {
                    return;
                }

                ArchitectureSummary = _insightsModel.ArchitectureSummary;
                InsightSummary = insightSummary;
                MarkdownPreview = preview;
                RebuildDiagramItems(diagrams);
            }
            catch (OperationCanceledException)
            {
            }
            catch (Exception ex)
            {
                MarkdownPreview = string.Empty;
                DiagramItems.Clear();
                SelectedDiagram = null;
                InsightSummary = string.Empty;
                ArchitectureSummary = string.Empty;
                DiagramErrorMessage = ex.Message;
                StatusMessage = "Preview unavailable: " + ex.Message;
            }
            finally
            {
                if (_previewCts == previewCts)
                {
                    IsPreviewLoading = false;
                }
            }
        }

        private string GenerateMarkdownPreview(SolutionDesignModel designModel)
        {
            switch (SelectedDocumentType)
            {
                case DocumentType.Readme:
                    return _readmeGenerator.GenerateMarkdown(designModel);
                case DocumentType.Hld:
                    return _hldGenerator.GenerateMarkdown(designModel);
                case DocumentType.Lld:
                    return _lldGenerator.GenerateMarkdown(designModel);
                default:
                    return string.Empty;
            }
        }

        private void RebuildDiagramItems(IList<DiagramPreviewItem> diagrams)
        {
            var currentTitle = SelectedDiagram == null ? string.Empty : SelectedDiagram.Title;

            DiagramItems.Clear();
            foreach (var diagram in diagrams)
            {
                DiagramItems.Add(diagram);
            }

            SelectedDiagram = DiagramItems.FirstOrDefault(d => string.Equals(d.Title, currentTitle, StringComparison.OrdinalIgnoreCase))
                              ?? DiagramItems.FirstOrDefault();
        }

        private List<DiagramPreviewItem> BuildDiagramItems(SolutionDesignModel designModel, CodebaseInsightsModel insights)
        {
            var diagrams = new List<DiagramPreviewItem>();

            if (SelectedDocumentType == DocumentType.Readme || SelectedDocumentType == DocumentType.Hld)
            {
                diagrams.Add(new DiagramPreviewItem
                {
                    Key = SelectedDocumentType == DocumentType.Readme ? DocumentDiagramKeys.ReadmeArchitecture : DocumentDiagramKeys.HldArchitecture,
                    Title = "Layered Architecture",
                    Description = "Executive architecture view showing how the major layers are separated.",
                    Caption = "Layered architecture showing presentation, business, data, and shared capabilities.",
                    MermaidText = _diagramGeneratorService.GenerateLayeredArchitectureDiagram(designModel)
                });
                diagrams.Add(new DiagramPreviewItem
                {
                    Key = SelectedDocumentType == DocumentType.Readme ? DocumentDiagramKeys.ReadmeFlow : DocumentDiagramKeys.HldFlow,
                    Title = "Solution Collaboration",
                    Description = "Project relationships that explain how responsibilities connect across the solution.",
                    Caption = "Solution collaboration view showing how the major projects depend on each other.",
                    MermaidText = _diagramGeneratorService.GenerateProjectDependencyDiagram(designModel)
                });
            }
            else if (SelectedDocumentType == DocumentType.Lld)
            {
                foreach (var project in designModel.Projects
                    .Where(p => p.Classes.Count > 0)
                    .OrderByDescending(p => p.Classes.Count)
                    .ThenBy(p => p.ProjectName, StringComparer.OrdinalIgnoreCase)
                    .Take(6))
                {
                    diagrams.Add(new DiagramPreviewItem
                    {
                        Key = DocumentDiagramKeys.BuildLldProjectKey(project.ProjectName),
                        Title = project.ProjectName + " Class Diagram",
                        Description = project.ProjectType + " project with top classes by structural weight.",
                        Caption = "Class relationships for the most important implementation types in " + project.ProjectName + ".",
                        MermaidText = _diagramGeneratorService.GenerateClassDiagram(project, 8)
                    });
                }
            }

            if (diagrams.Count == 0)
            {
                diagrams.Add(new DiagramPreviewItem
                {
                    Title = "No Diagram Available",
                    Description = "The current selection does not expose a diagram preview.",
                    MermaidText = string.Empty
                });
            }

            return diagrams;
        }

        private static string BuildInsightSummary(CodebaseInsightsModel insights)
        {
            return string.Join(
                Environment.NewLine,
                new[]
                {
                    "Total classes: " + insights.TotalClasses,
                    "Total interfaces: " + insights.TotalInterfaces,
                    "Average methods per class: " + insights.AverageMethodsPerClass.ToString("F2"),
                    "Largest project: " + (string.IsNullOrWhiteSpace(insights.LargestProject) ? "N/A" : insights.LargestProject + " (" + insights.LargestProjectClassCount + " classes)"),
                    "Layer classification: " + string.Join(", ", insights.LayerClassifications.Select(l => l.ProjectName + "=" + l.LayerName))
                });
        }

        private void RaiseGenerateRequested()
        {
            GenerateRequested?.Invoke(this, EventArgs.Empty);
        }

        public async Task GenerateWithAssetsAsync(IList<DocumentDiagramAsset> diagramAssets)
        {
            if (string.IsNullOrWhiteSpace(OutputDirectory))
            {
                StatusMessage = "Error: Please specify an output directory.";
                return;
            }

            IsGenerating = true;
            StatusMessage = "Preparing enterprise documentation package...";
            GeneratedFiles.Clear();
            Progress = 0;
            _cts = new CancellationTokenSource();

            try
            {
                if (_designModel == null)
                {
                    _designModel = await _designExtractorService.ExtractAsync(_solution, _cts.Token);
                }

                _cts.Token.ThrowIfCancellationRequested();
                Progress = 0.25d;
                StatusMessage = "Writing document output without blocking the UI...";

                var files = await Task.Run(() => GenerateDocuments(_designModel, diagramAssets, _cts.Token), _cts.Token);

                Progress = 1d;
                StatusMessage = string.Format("Success! Generated {0} document in {1} format.", SelectedDocumentType, SelectedFormat);
                foreach (var path in files)
                {
                    GeneratedFiles.Add(path);
                }
            }
            catch (OperationCanceledException)
            {
                StatusMessage = "Generation canceled.";
            }
            catch (Exception ex)
            {
                StatusMessage = "Critical Error: " + ex.Message;
                DiagramErrorMessage = ex.Message;
            }
            finally
            {
                IsGenerating = false;
                _cts = null;
            }
        }

        private List<string> GenerateDocuments(SolutionDesignModel designModel, IList<DocumentDiagramAsset> diagramAssets, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            switch (SelectedDocumentType)
            {
                case DocumentType.Readme:
                    return _readmeGenerator.Generate(designModel, OutputDirectory, SelectedFormat, diagramAssets);
                case DocumentType.Hld:
                    return _hldGenerator.Generate(designModel, OutputDirectory, SelectedFormat, diagramAssets);
                case DocumentType.Lld:
                    return _lldGenerator.Generate(designModel, OutputDirectory, SelectedFormat, diagramAssets);
                default:
                    return new List<string>();
            }
        }

        private void BrowseFolder()
        {
            using (var dialog = new FolderBrowserDialog())
            {
                dialog.Description = "Select a folder to save generated documents";
                dialog.SelectedPath = OutputDirectory;
                if (dialog.ShowDialog() == DialogResult.OK)
                {
                    OutputDirectory = dialog.SelectedPath;
                }
            }
        }

        private void OpenFolder()
        {
            if (Directory.Exists(OutputDirectory))
            {
                Process.Start("explorer.exe", OutputDirectory);
            }
        }

        private void Cancel()
        {
            _cts?.Cancel();
            _previewCts?.Cancel();
            StatusMessage = "Canceling process...";
        }

        protected void OnPropertyChanged([CallerMemberName] string propertyName = null)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }
    }
}
