namespace ScanSharp.UI.ViewModels
{
    public class DiagramPreviewItem
    {
        public string Key { get; set; }

        public string Title { get; set; }

        public string Description { get; set; }

        public string Caption { get; set; }

        public string MermaidText { get; set; }

        public override string ToString()
        {
            return Title ?? string.Empty;
        }
    }
}
