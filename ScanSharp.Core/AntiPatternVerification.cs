using System;
using System.IO;
using System.Collections.Generic;
using System.Data;

namespace ScanSharp.Core
{
    /// <summary>
    /// Temporary class used to verify the performance rules in a real scan.
    /// </summary>
    public class AntiPatternVerification
    {
        private dynamic dbContext;

        public void TestNPlusOne()
        {
            for (int i = 0; i < 10; i++)
            {
                var data = dbContext.Items.ToList();
            }
        }

        public void TestBlockingIo()
        {
            foreach (var path in new string[] { "a.txt" })
            {
                var content = File.ReadAllText(path);
            }
        }

        public void TestMissingCache(int id)
        {
            var name1 = FetchExpensiveName(id);
            var name2 = FetchExpensiveName(id);
        }

        private string FetchExpensiveName(int id) => "Test";

        public void TestViewStateBloat()
        {
            // ViewState or Session assignment bloat
            var session = new Dictionary<string, object>();
            session["LargeData"] = new DataTable();
            
            // Simulating Session usage pattern
            var Session = new Dictionary<string, object>();
            Session["LargeData"] = new DataTable();
        }
    }
}
