using Microsoft.SqlServer.TransactSql.ScriptDom;
using System;
using System.Diagnostics;

namespace ScanSharp.Core.Database
{
    /// <summary>
    /// Factory to construct version-appropriate TSqlParser instances based on ServerVersion metadata.
    /// </summary>
    public static class TSqlParserFactory
    {
        /// <summary>
        /// Creates a TSqlParser corresponding to the major version of the SQL Server instance.
        /// </summary>
        public static TSqlParser CreateParser(string serverVersion, out string logMessage)
        {
            if (string.IsNullOrWhiteSpace(serverVersion))
            {
                logMessage = "Server version is null or empty. Falling back to newest TSql160Parser.";
                Trace.WriteLine(logMessage);
                return new TSql160Parser(initialQuotedIdentifiers: true);
            }

            try
            {
                var parts = serverVersion.Split('.');
                if (parts.Length > 0 && int.TryParse(parts[0], out int major))
                {
                    switch (major)
                    {
                        case 9:
                            logMessage = "Instantiating TSql90Parser for SQL Server 2005.";
                            return new TSql90Parser(initialQuotedIdentifiers: true);
                        case 10:
                            logMessage = "Instantiating TSql100Parser for SQL Server 2008.";
                            return new TSql100Parser(initialQuotedIdentifiers: true);
                        case 11:
                            logMessage = "Instantiating TSql110Parser for SQL Server 2012.";
                            return new TSql110Parser(initialQuotedIdentifiers: true);
                        case 12:
                            logMessage = "Instantiating TSql120Parser for SQL Server 2014.";
                            return new TSql120Parser(initialQuotedIdentifiers: true);
                        case 13:
                            logMessage = "Instantiating TSql130Parser for SQL Server 2016.";
                            return new TSql130Parser(initialQuotedIdentifiers: true);
                        case 14:
                            logMessage = "Instantiating TSql140Parser for SQL Server 2017.";
                            return new TSql140Parser(initialQuotedIdentifiers: true);
                        case 15:
                            logMessage = "Instantiating TSql150Parser for SQL Server 2019.";
                            return new TSql150Parser(initialQuotedIdentifiers: true);
                        case 16:
                            logMessage = "Instantiating TSql160Parser for SQL Server 2022.";
                            return new TSql160Parser(initialQuotedIdentifiers: true);
                        default:
                            if (major > 16)
                            {
                                logMessage = $"SQL Server version {major} is newer than supported. Defaulting to TSql160Parser.";
                                Trace.WriteLine(logMessage);
                                return new TSql160Parser(initialQuotedIdentifiers: true);
                            }
                            break;
                    }
                }
            }
            catch (Exception ex)
            {
                logMessage = $"Error parsing server version '{serverVersion}': {ex.Message}. Falling back to TSql160Parser.";
                Trace.WriteLine(logMessage);
                return new TSql160Parser(initialQuotedIdentifiers: true);
            }

            logMessage = $"Unrecognized server version '{serverVersion}'. Falling back to TSql160Parser.";
            Trace.WriteLine(logMessage);
            return new TSql160Parser(initialQuotedIdentifiers: true);
        }
    }
}
