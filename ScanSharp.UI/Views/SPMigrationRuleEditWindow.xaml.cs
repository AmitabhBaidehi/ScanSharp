using ScanSharp.Core.Models;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

namespace ScanSharp.UI.Views
{
    public partial class SPMigrationRuleEditWindow : Window
    {
        private readonly SPMigrationRuleModel _model;

        public SPMigrationRuleEditWindow(SPMigrationRuleModel model)
        {
            InitializeComponent();
            _model = model ?? throw new ArgumentNullException(nameof(model));

            PopulateForm();
        }

        private void PopulateForm()
        {
            txtRuleId.Text = _model.RuleId;
            txtCategory.Text = _model.Category;
            txtTitle.Text = _model.Title;
            txtDescription.Text = _model.Description;
            txtRecommendation.Text = _model.Recommendation;
            txtPattern.Text = _model.Pattern;
            txtBaseEffort.Text = _model.BaseEffortHours.ToString();
            txtViolationEffort.Text = _model.EffortPerViolationHours.ToString();
            txtFixExample.Text = _model.FixExample;
            txtFileTypes.Text = _model.FileTypes != null ? string.Join(", ", _model.FileTypes) : "";
            chkEnabled.IsChecked = _model.Enabled;

            foreach (ComboBoxItem item in cmbSeverity.Items)
            {
                if (string.Equals(item.Content.ToString(), _model.Severity, StringComparison.OrdinalIgnoreCase))
                {
                    cmbSeverity.SelectedItem = item;
                    break;
                }
            }
            if (cmbSeverity.SelectedItem == null) cmbSeverity.SelectedIndex = 2; // Medium default
        }

        private void OnSaveClick(object sender, RoutedEventArgs e)
        {
            if (string.IsNullOrWhiteSpace(txtRuleId.Text))
            {
                MessageBox.Show("Rule ID cannot be empty.", "Validation Error", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            _model.RuleId = txtRuleId.Text.Trim();
            _model.Category = string.IsNullOrWhiteSpace(txtCategory.Text) ? "General" : txtCategory.Text.Trim();
            _model.Title = txtTitle.Text.Trim();
            _model.Description = txtDescription.Text.Trim();
            _model.Recommendation = txtRecommendation.Text.Trim();
            _model.Pattern = txtPattern.Text.Trim();
            _model.FixExample = txtFixExample.Text.Trim();
            _model.Enabled = chkEnabled.IsChecked == true;

            if (cmbSeverity.SelectedItem is ComboBoxItem selItem)
            {
                _model.Severity = selItem.Content.ToString();
            }

            double baseEffort = 4.0;
            double.TryParse(txtBaseEffort.Text, out baseEffort);
            _model.BaseEffortHours = baseEffort;

            double violEffort = 0.5;
            double.TryParse(txtViolationEffort.Text, out violEffort);
            _model.EffortPerViolationHours = violEffort;

            _model.FileTypes = txtFileTypes.Text.Split(new[] { ',', ';' }, StringSplitOptions.RemoveEmptyEntries)
                                                .Select(f => f.Trim().ToLower())
                                                .ToList();

            DialogResult = true;
            Close();
        }

        private void OnCancelClick(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
            Close();
        }
    }
}
