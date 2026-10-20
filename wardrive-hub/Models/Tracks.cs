namespace WardriveHub.Models;

public enum UploadStatus
{
    Unknown,
    Pending,
    Running,
    Success,
    Failed,
    Skipped
}

public class TargetUploadState
{
    public UploadStatus Status { get; set; } = UploadStatus.Unknown;
    public DateTimeOffset? At { get; set; }
    public string Message { get; set; } = "";
    public int Files { get; set; }
    public long Bytes { get; set; }
}

public class TrackInfo
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    /// <summary>Woher die Datei kam (kann später gelöscht werden).</summary>
    public string SourcePath { get; set; } = "";
    public string SourceFile { get; set; } = "";
    public long SourceBytes { get; set; }
    public DateTimeOffset ImportedAt { get; set; }
    public DateTimeOffset? FirstSeen { get; set; }
    public DateTimeOffset? LastSeen { get; set; }
    public int PointCount { get; set; }
    public int RowCount { get; set; }
    public double? MinLat { get; set; }
    public double? MinLon { get; set; }
    public double? MaxLat { get; set; }
    public double? MaxLon { get; set; }
    /// <summary>Erkanntes Quellformat: wigle16 | wigle1 | generic | unknown</summary>
    public string Format { get; set; } = "unknown";
    public int CellCount { get; set; }
    public bool SourceStillExists { get; set; }
    public Dictionary<string, TargetUploadState> Uploads { get; set; } = new();

    /// <summary>Dateinamen im data\tracks-Ordner (Original, kanonisch, Punkte, Netze).</summary>
    public string RawFile { get; set; } = "";
    public string CanonicalFile { get; set; } = "";
    public string PointsFile { get; set; } = "";
    public string NetFile { get; set; } = "";
}

public sealed class NetInfo
{
    public string Mac { get; set; } = "";
    public string Ssid { get; set; } = "";
    public int Rssi { get; set; }
    public string Type { get; set; } = "WIFI";
}

public class TrackPoint
{
    public double Lat { get; set; }
    public double Lon { get; set; }
    public long Ts { get; set; }
    public int Row { get; set; }
}

public class UploadJobRequest
{
    public string[] Targets { get; set; } = Array.Empty<string>();
    public string[] TrackIds { get; set; } = Array.Empty<string>();
    public bool DeleteSourceCsv { get; set; }
    /// <summary>"upload" (Standard) oder "convert" - nur die Datei erzeugen, nicht senden.</summary>
    public string Mode { get; set; } = "upload";
    /// <summary>Welche Datenart: Wardrive, Adsb oder Mesh.</summary>
    public DataKind Kind { get; set; } = DataKind.Wardrive;
    /// <summary>Mehrere Datenarten in einem Auftrag (Favoriten-Upload).</summary>
    public DataKind[] Kinds { get; set; } = { DataKind.Wardrive };
    /// <summary>Ein gespeicherter Favorit, der diesen Auftrag ausgeloest hat.</summary>
    public string? FavoriteId { get; set; }
    /// <summary>Ziel -&gt; Format-Override (asis | wigle16 | wigle1 | auto)</summary>
    public Dictionary<string, string> Formats { get; set; } = new();
}

public class UploadJobItem
{
    public string TrackId { get; set; } = "";
    public string TrackName { get; set; } = "";
    public string Target { get; set; } = "";
    public DataKind Kind { get; set; } = DataKind.Wardrive;
    public UploadStatus Status { get; set; } = UploadStatus.Pending;
    public string Message { get; set; } = "";
    public int Files { get; set; }
    public long Bytes { get; set; }
    public DateTimeOffset? StartedAt { get; set; }
    public DateTimeOffset? FinishedAt { get; set; }
}

public class UploadJob
{
    public string Id { get; set; } = "";
    public DateTimeOffset StartedAt { get; set; }
    public DateTimeOffset? FinishedAt { get; set; }
    public bool Running { get; set; }
    public DataKind Kind { get; set; } = DataKind.Wardrive;
    public DataKind[] Kinds { get; set; } = { DataKind.Wardrive };
    public string? FavoriteId { get; set; }
    public string CurrentItem { get; set; } = "";
    public int Done { get; set; }
    public int Total { get; set; }
    public long Bytes { get; set; }
    public long BytesToday { get; set; }
    public List<UploadJobItem> Items { get; set; } = new();
    public string Message { get; set; } = "";
}

public class ImportResult
{
    public int Imported { get; set; }
    public int Skipped { get; set; }
    public int Failed { get; set; }
    public int Deleted { get; set; }
    public List<string> Notes { get; set; } = new();
}
