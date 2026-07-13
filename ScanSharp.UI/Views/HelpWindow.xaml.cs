using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.IO;
using System.Windows;

namespace ScanSharp.UI.Views
{
    public partial class HelpWindow : Window
    {
        public List<RuleReferenceItem> AllRules { get; set; } = new List<RuleReferenceItem>();

        public HelpWindow(int selectedTabIndex = 0)
        {
            InitializeComponent();
            LoadRuleReference();
            DataContext = this;
            
            if (selectedTabIndex >= 0 && selectedTabIndex < MainTabs.Items.Count)
            {
                MainTabs.SelectedIndex = selectedTabIndex;
            }
        }

        private void LoadRuleReference()
        {
            string path = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "resources", "rules.json");
            if (File.Exists(path))
            {
                var json = File.ReadAllText(path);
                var config = JsonConvert.DeserializeObject<RulesRoot>(json);
                if (config != null)
                {
                    AllRules = config.Rules;
                }
            }
        }

        public class RuleReferenceItem
        {
            public string RuleId { get; set; } = string.Empty;
            public string Category { get; set; } = string.Empty;
            public string Description { get; set; } = string.Empty;
        }

        private class RulesRoot
        {
            public List<RuleReferenceItem> Rules { get; set; } = new List<RuleReferenceItem>();
        }
    }
}
