namespace WardriveHub.Models;

/// <summary>Body fuer PUT /api/settings.</summary>
public sealed class SettingsPayload
{
    public string[]? CsvFolders { get; set; }
    public bool DeleteCsvAfterImport { get; set; }
    public bool AutoImportOnStart { get; set; } = true;
    public bool DeleteCsvAfterUpload { get; set; }
    public bool ConvertInBackground { get; set; } = true;
    public MapSettings? Map { get; set; }
    public AdsbSettings? Adsb { get; set; }
    public MeshSettings? Mesh { get; set; }
    public List<UploadFavorite>? Favorites { get; set; }
    /// <summary>URL der Versionsdatei fuer die Update-Pruefung (leer = aus).</summary>
    public string? UpdateUrl { get; set; }
    public Dictionary<string, TargetPayload>? Targets { get; set; }
    /// <summary>Pfade "ziel.feld" zum Loeschen der gespeicherten Secrets.</summary>
    public List<string>? Clear { get; set; }
}

public sealed class TargetPayload
{
    public bool Enabled { get; set; } = true;
    public Dictionary<string, string>? Options { get; set; }
    public Dictionary<string, string>? Values { get; set; }
}

public sealed class TestRequest
{
    public string TargetId { get; set; } = "";
}

public sealed class ImportRequest
{
    public string[]? Folders { get; set; }
    public bool DeleteAfter { get; set; }
}

public sealed class MergeRequest
{
    public string[] TrackIds { get; set; } = Array.Empty<string>();
    public bool RemoveDuplicates { get; set; } = true;
    public string Name { get; set; } = "merged";
}

public sealed class ResetBudgetRequest
{
    public string? Scope { get; set; }
}

public sealed class CheckCellsRequest
{
    /// <summary>Liste von [mcc, mnc, cid].</summary>
    public List<int[]>? Cells { get; set; }
}
