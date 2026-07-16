using Newtonsoft.Json;
using ScanSharp.Core.Models.Database;
using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace ScanSharp.Core.Database
{
    /// <summary>
    /// Service to load, save, and delete database connection profiles.
    /// Encrypts credentials using DPAPI.
    /// </summary>
    public class ConnectionProfileService
    {
        private readonly string _profilesDirectory;

        /// <summary>
        /// Instantiates a new ConnectionProfileService and ensures app data directories are created.
        /// </summary>
        public ConnectionProfileService()
        {
            var appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            _profilesDirectory = Path.Combine(appData, "ScanSharp", "connections");
            if (!Directory.Exists(_profilesDirectory))
            {
                Directory.CreateDirectory(_profilesDirectory);
            }
        }

        /// <summary>
        /// Encrypts password string using Windows DPAPI.
        /// </summary>
        public string EncryptPassword(string password)
        {
            if (string.IsNullOrEmpty(password)) return string.Empty;
            try
            {
                var bytes = Encoding.UTF8.GetBytes(password);
                var encrypted = ProtectedData.Protect(bytes, null, DataProtectionScope.CurrentUser);
                return Convert.ToBase64String(encrypted);
            }
            catch (Exception ex)
            {
                throw new InvalidOperationException("Failed to encrypt password using DPAPI.", ex);
            }
        }

        /// <summary>
        /// Decructs DPAPI-encrypted password string.
        /// </summary>
        public string DecryptPassword(string encryptedPassword)
        {
            if (string.IsNullOrEmpty(encryptedPassword)) return string.Empty;
            try
            {
                var bytes = Convert.FromBase64String(encryptedPassword);
                var decrypted = ProtectedData.Unprotect(bytes, null, DataProtectionScope.CurrentUser);
                return Encoding.UTF8.GetString(decrypted);
            }
            catch
            {
                return string.Empty;
            }
        }

        /// <summary>
        /// Saves a profile to disk.
        /// </summary>
        public void SaveProfile(DatabaseProfile profile)
        {
            var fileName = GetSafeFileName(profile.ProfileName) + ".json";
            var filePath = Path.Combine(_profilesDirectory, fileName);
            var json = JsonConvert.SerializeObject(profile, Formatting.Indented);
            File.WriteAllText(filePath, json);
        }

        /// <summary>
        /// Loads all saved database connection profiles.
        /// </summary>
        public List<DatabaseProfile> LoadAllProfiles()
        {
            var list = new List<DatabaseProfile>();
            if (!Directory.Exists(_profilesDirectory)) return list;

            var files = Directory.GetFiles(_profilesDirectory, "*.json");
            foreach (var file in files)
            {
                try
                {
                    var json = File.ReadAllText(file);
                    var profile = JsonConvert.DeserializeObject<DatabaseProfile>(json);
                    if (profile != null)
                    {
                        list.Add(profile);
                    }
                }
                catch
                {
                    // Ignore malformed files
                }
            }
            return list;
        }

        /// <summary>
        /// Deletes a connection profile.
        /// </summary>
        public void DeleteProfile(string profileName)
        {
            var fileName = GetSafeFileName(profileName) + ".json";
            var filePath = Path.Combine(_profilesDirectory, fileName);
            if (File.Exists(filePath))
            {
                File.Delete(filePath);
            }
        }

        private string GetSafeFileName(string name)
        {
            foreach (char c in Path.GetInvalidFileNameChars())
            {
                name = name.Replace(c, '_');
            }
            return name;
        }
    }
}
