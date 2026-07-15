using System;
using System.Collections.Generic;

namespace ScanSharp.Core.Models
{
    /// <summary>
    /// Represents a named rule-configuration profile.
    /// </summary>
    public class ProfileModel
    {
        /// <summary>
        /// Gets or sets the name of the profile.
        /// </summary>
        public string ProfileName { get; set; }

        /// <summary>
        /// Gets or sets the set of rule IDs that are enabled in this profile.
        /// </summary>
        public HashSet<string> EnabledRuleIds { get; set; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        /// <summary>
        /// Gets or sets the creation timestamp of this profile.
        /// </summary>
        public DateTime CreatedDate { get; set; } = DateTime.UtcNow;
    }
}
