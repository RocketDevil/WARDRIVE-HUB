namespace WardriveHub.Models;

/// <summary>Everything the user can maintain in the settings.</summary>
public class AppSettings
{
    public string[] CsvFolders { get; set; } = Array.Empty<string>();
    public bool DeleteCsvAfterImport { get; set; }
    public bool AutoImportOnStart { get; set; } = true;
    public bool DeleteCsvAfterUpload { get; set; }
    public bool ConvertInBackground { get; set; } = true;

    public MapSettings Map { get; set; } = new();
    public AdsbSettings Adsb { get; set; } = new();
    public MeshSettings Mesh { get; set; } = new();

    /// <summary>Saved multi-file uploads (favorites).</summary>
    public List<UploadFavorite> Favorites { get; set; } = new();
    /// <summary>URL of the version file for the update check (empty = off).</summary>
    public string UpdateUrl { get; set; } = "";

    /// <summary>Credentials and options per target id.</summary>
    public Dictionary<string, TargetSettings> Targets { get; set; } = new();
}

/// <summary>
/// A saved multi-file upload: several sources go out in one go
/// to the targets that fit the respective data kind.
/// </summary>
public class UploadFavorite
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N")[..8];
    public string Name { get; set; } = "Favorit";
    public bool Enabled { get; set; } = true;
    /// <summary>Target ids - each target only takes the data that fits its data kind.</summary>
    public string[] Targets { get; set; } = Array.Empty<string>();
    /// <summary>Wigle tracks (CSV).</summary>
    public string[] TrackIds { get; set; } = Array.Empty<string>();
    /// <summary>Send the current ADS-B source (JSON) along.</summary>
    public bool IncludeAdsb { get; set; }
    /// <summary>Send the current mesh source along.</summary>
    public bool IncludeMesh { get; set; }
    /// <summary>Delete the original CSV after the upload.</summary>
    public bool DeleteAfter { get; set; }
    /// <summary>upload | convert</summary>
    public string Mode { get; set; } = "upload";
}

public class TargetSettings
{
    public bool Enabled { get; set; } = true;
    /// <summary>Credential fields (key -&gt; value).</summary>
    public Dictionary<string, string> Values { get; set; } = new();
    /// <summary>Non-secret options (mode, format, device_id ...).</summary>
    public Dictionary<string, string> Options { get; set; } = new();
}

public class MapSettings
{
    public string Basemap { get; set; } = "esri-dark";
    public bool ShowHeatmap { get; set; } = true;
    public bool ShowPoints { get; set; }
    public int PointLimit { get; set; } = 80_000;
}

/// <summary>Where the ADS-B data comes from.</summary>
public class AdsbSettings
{
    /// <summary>url | file | serial</summary>
    public string Source { get; set; } = "url";
    /// <summary>dump1090/readsb/tar1090: http://localhost:8080/data/aircraft.json</summary>
    public string Url { get; set; } = "http://localhost:8080/data/aircraft.json";
    /// <summary>aircraft.json / *.log (SBS) / *.sbs</summary>
    public string File { get; set; } = "";
    /// <summary>COM port of a Mayhem/PortaPack console</summary>
    public string Port { get; set; } = "";
    public int Baud { get; set; } = 115_200;
    /// <summary>Receiver position - reference for the outlier filter.</summary>
    public double? HomeLat { get; set; }
    public double? HomeLon { get; set; }
}

/// <summary>Where the mesh data comes from.</summary>
public class MeshSettings
{
    /// <summary>url | file | serial</summary>
    public string Source { get; set; } = "file";
    /// <summary>e.g. http://192.168.x.x/json/nodes (Meshtastic web server) or map.meshcore.io</summary>
    public string Url { get; set; } = "";
    /// <summary>JSON file with contacts/node infos</summary>
    public string File { get; set; } = "";
    /// <summary>COM port (MeshCore/Meshtastic console)</summary>
    public string Port { get; set; } = "";
    public int Baud { get; set; } = 115_200;
    /// <summary>auto | meshcore | meshtastic</summary>
    public string Protocol { get; set; } = "auto";
}
