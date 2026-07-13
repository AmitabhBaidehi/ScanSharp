namespace ScanSharp.Core.Scanner
{
    /// <summary>
    /// Constants for canonical file type tokens used throughout the rule engine
    /// and file analyzer routing. These must exactly match the values returned
    /// by each analyzer and the strings used in ICodeReviewRule.AppliesTo().
    /// </summary>
    public static class FileTypeTokens
    {
        /// <summary>C# source files (.cs, .aspx.cs, .ascx.cs).</summary>
        public const string CSharp = "cs";

        /// <summary>ASP.NET markup files (.aspx, .ascx, .master).</summary>
        public const string Aspx = "aspx";

        /// <summary>JavaScript files (.js).</summary>
        public const string Js = "js";

        /// <summary>CSS stylesheets (.css).</summary>
        public const string Css = "css";

        /// <summary>Configuration files (web.config, *.config).</summary>
        public const string Config = "config";

        /// <summary>XML and SharePoint descriptor files (.xml, .feature, .elements.xml).</summary>
        public const string Xml = "xml";
    }
}
