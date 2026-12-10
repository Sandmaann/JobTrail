using System.ComponentModel.DataAnnotations;

namespace JobTrail.Infrastructure.Storage;

/// <summary>Where JobTrail keeps its runtime data (database, keys).</summary>
public sealed class StorageOptions
{
    public const string SectionName = "Storage";

    /// <summary>Directory for the SQLite database and other runtime data. Relative paths are resolved against the content root.</summary>
    [Required(AllowEmptyStrings = false)]
    public string DataDirectory { get; set; } = "/data";
}
