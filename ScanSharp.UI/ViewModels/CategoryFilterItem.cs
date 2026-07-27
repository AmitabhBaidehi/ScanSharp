using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace ScanSharp.UI.ViewModels
{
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

        public bool IsSelected
        {
            get => _isSelected;
            set { _isSelected = value; OnPropertyChanged(); }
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
