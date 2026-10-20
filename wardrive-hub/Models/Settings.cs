namespace WardriveHub.Models;

/// <summary>Alles was der Nutzer in den Einstellungen pflegen kann.</summary>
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

    /// <summary>Gespeicherte Multi-Datei-Uploads (Favoriten).</summary>
    public List<UploadFavorite> Favorites { get; set; } = new();
    /// <summary>URL der Versionsdatei fuer die Update-Pruefung (leer = aus).</summary>
    public string UpdateUrl { get; set; } = "";

    /// <summary>Pro Ziel-ID die Credentials und Optionen.</summary>
    public Dictionary<string, TargetSettings> Targets { get; set; } = new();
}

/// <summary>
/// Ein gespeicherter Multi-Datei-Upload: mehrere Quellen gehen in einem Zug
/// an die Ziele, die zur jeweiligen Datenart passen.
/// </summary>
public class UploadFavorite
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N")[..8];
    public string Name { get; set; } = "Favorit";
    public bool Enabled { get; set; } = true;
    /// <summary>Ziel-IDs - jedes Ziel nimmt die Daten, die zu seiner Datenart passen.</summary>
    public string[] Targets { get; set; } = Array.Empty<string>();
    /// <summary>Wigle-Tracks (CSV).</summary>
    public string[] TrackIds { get; set; } = Array.Empty<string>();
    /// <summary>Die aktuelle ADS-B-Quelle (JSON) mitschicken.</summary>
    public bool IncludeAdsb { get; set; }
    /// <summary>Die aktuelle Mesh-Quelle mitschicken.</summary>
    public bool IncludeMesh { get; set; }
    /// <summary>Original-CSV nach dem Upload loeschen.</summary>
    public bool DeleteAfter { get; set; }
    /// <summary>upload | convert</summary>
    public string Mode { get; set; } = "upload";
}

public class TargetSettings
{
    public bool Enabled { get; set; } = true;
    /// <summary>Credential-Felder (Schlüssel -&gt; Wert).</summary>
    public Dictionary<string, string> Values { get; set; } = new();
    /// <summary>Nicht geheime Optionen (Modus, Format, device_id ...).</summary>
    public Dictionary<string, string> Options { get; set; } = new();
}

public class MapSettings
{
    public string Basemap { get; set; } = "esri-dark";
    public bool ShowHeatmap { get; set; } = true;
    public bool ShowPoints { get; set; }
    public int PointLimit { get; set; } = 80_000;
}

/// <summary>Woher die ADS-B-Daten kommen.</summary>
public class AdsbSettings
{
    /// <summary>url | file | serial</summary>
    public string Source { get; set; } = "url";
    /// <summary>dump1090/readsb/tar1090: http://localhost:8080/data/aircraft.json</summary>
    public string Url { get; set; } = "http://localhost:8080/data/aircraft.json";
    /// <summary>aircraft.json / *.log (SBS) / *.sbs</summary>
    public string File { get; set; } = "";
    /// <summary>COM-Port eines Mayhem/PortaPack-Konsolen</summary>
    public string Port { get; set; } = "";
    public int Baud { get; set; } = 115_200;
    /// <summary>Empfaengerposition - Referenz fuer den Ausreisserfilter.</summary>
    public double? HomeLat { get; set; }
    public double? HomeLon { get; set; }
}

/// <summary>Woher die Mesh-Daten kommen.</summary>
public class MeshSettings
{
    /// <summary>url | file | serial</summary>
    public string Source { get; set; } = "file";
    /// <summary>z.B. http://192.168.x.x/json/nodes (Meshtastic-Webserver) oder map.meshcore.io</summary>
    public string Url { get; set; } = "";
    /// <summary>JSON-Datei mit Kontakten/Node-Infos</summary>
    public string File { get; set; } = "";
    /// <summary>COM-Port (MeshCore/Meshtastic Konsole)</summary>
    public string Port { get; set; } = "";
    public int Baud { get; set; } = 115_200;
    /// <summary>auto | meshcore | meshtastic</summary>
    public string Protocol { get; set; } = "auto";
}
