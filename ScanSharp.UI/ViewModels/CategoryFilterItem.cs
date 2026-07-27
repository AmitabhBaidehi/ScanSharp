using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text;

namespace ScanSharp.UI.ViewModels
{
    public class CategoryRuleSummary
    {
        public string RuleId { get; set; } = string.Empty;
        public string Title { get; set; } = string.Empty;
        public string Severity { get; set; } = string.Empty;
    }

    /// <summary>
    /// Represents a rule category checkbox state item for pre-scan filtering.
    /// </summary>
    public class CategoryFilterItem : INotifyPropertyChanged
    {
        private string _categoryName = string.Empty;
        private bool _isSelected = true;

        public string CategoryName
        {
            get => _categoryName;
            set { _categoryName = value; OnPropertyChanged(); }
        }

        public Action OnSelectionChanged { get; set; }

        public bool IsSelected
        {
            get => _isSelected;
            set
            {
                if (_isSelected != value)
                {
                    _isSelected = value;
                    OnPropertyChanged();
                    OnSelectionChanged?.Invoke();
                }
            }
        }

        public List<CategoryRuleSummary> Rules { get; set; } = new List<CategoryRuleSummary>();

        public string ToolTipText
        {
            get
            {
                if (Rules == null || Rules.Count == 0)
                    return $"Category: {CategoryName}\nIncludes active rules for {CategoryName}.";

                var sb = new StringBuilder();
                sb.AppendLine($"📋 {CategoryName} ({Rules.Count} Rules):");
                sb.AppendLine("────────────────────────────");
                foreach (var r in Rules.Take(12))
                {
                    sb.AppendLine($"• [{r.RuleId}] {r.Title}");
                }
                if (Rules.Count > 12)
                {
                    sb.AppendLine($"• ...and {Rules.Count - 12} more rules");
                }
                return sb.ToString().TrimEnd();
            }
        }

        public CategoryFilterItem()
        {
        }

        public CategoryFilterItem(string categoryName, bool isSelected = true)
        {
            CategoryName = categoryName;
            IsSelected = isSelected;
        }

        public event PropertyChangedEventHandler PropertyChanged;
        protected void OnPropertyChanged([CallerMemberName] string propertyName = null)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }
    }
}
