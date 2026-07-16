using System;

namespace ScanSharp.Core.Models.Database
{
    /// <summary>
    /// Represents a saved database connection profile.
    /// </summary>
    public class DatabaseProfile
    {
        /// <summary>
        /// The unique name of the profile.
        /// </summary>
        public string ProfileName { get; set; }

        /// <summary>
        /// The SQL Server host address or instance name.
        /// </summary>
        public string Server { get; set; }

        /// <summary>
        /// Whether Windows Authentication (Integrated Security) is used.
        /// </summary>
        public bool UseWindowsAuth { get; set; }

        /// <summary>
        /// The SQL Server login username (if SQL Auth).
        /// </summary>
        public string Username { get; set; }

        /// <summary>
        /// The DPAPI-encrypted password string (if SQL Auth).
        /// </summary>
        public string EncryptedPassword { get; set; }

        /// <summary>
        /// The timestamp when the profile was saved.
        /// </summary>
        public DateTime CreatedDate { get; set; }
    }
}
