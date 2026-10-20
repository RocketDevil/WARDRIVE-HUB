namespace WardriveHub.Models;

/// <summary>
/// How the payload for a target is prepared.
/// "wigle16" is the canonical format - almost every database takes it directly.
/// Everything else is produced by the background converter.
/// </summary>
public enum PayloadFormat
{
    /// <summary>WiGLE 1.6 CSV (two header lines) - canonical.</summary>
    Wigle16,
    /// <summary>Legacy WiGLE v1 (WigleFi,TestDate,Time,...).</summary>
    Wigle1,
    /// <summary>OpenCellID cell CSV (mcc,mnc,lac,cellid,lon,lat,...).</summary>
    CellId,
    /// <summary>beaconDB /v2/geosubmit JSON (items[]).</summary>
    BeaconDb,
    /// <summary>THUGS(red) /api/v1/ingest JSON (observations[]).</summary>
    Thugs,
    /// <summary>WarDrivingMapper /api/v1/scans JSON (records[]).</summary>
    Wdm,
    /// <summary>wardriving.cc /api/captures JSON (Array).</summary>
    Wdcc,
    /// <summary>Wardrift /v1/ingest/signals JSON (envelope with items[]).</summary>
    WardriftJson,
    /// <summary>dump1090-style JSON (the format of the WDGWars web form).</summary>
    Dump1090Json,
    /// <summary>Wardrift (aircraft) - gzip JSON to /v1/ingest/signals.</summary>
    AdsbWardrift,
    /// <summary>WDGWars signed envelope (HMAC-SHA256) for aircraft or mesh nodes.</summary>
    WdgwarsEnvelope,
    /// <summary>The original file of the track, unchanged.</summary>
    Raw
}

public class CredentialField
{
    public string Key { get; set; } = "";
    public string Label { get; set; } = "";
    public string Placeholder { get; set; } = "";
    public bool Secret { get; set; } = true;
    public string Help { get; set; } = "";
    public string? Link { get; set; }
    public string LinkLabel { get; set; } = "";
}

public class TargetSpec
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string Description { get; set; } = "";
    public string Homepage { get; set; } = "";
    public string DocsUrl { get; set; } = "";
    /// <summary>Payload format that the background converter produces.</summary>
    public PayloadFormat Format { get; set; } = PayloadFormat.Wigle16;
    /// <summary>Accepts Wigle 1.6 CSV directly (without conversion).</summary>
    public bool AcceptsWigle16 { get; set; } = true;
    public bool NoAuth { get; set; }
    public List<CredentialField> Credentials { get; set; } = new();
    public List<string> Options { get; set; } = new();
    /// <summary>Maximum rows per request (0 = no limit).</summary>
    public int MaxRowsPerRequest { get; set; }
    /// <summary>Maximum bytes per request (0 = no limit).</summary>
    public int MaxBytesPerRequest { get; set; }
    /// <summary>Only cell/GSM data makes sense.</summary>
    public bool CellOnly { get; set; }
    /// <summary>Currently unreachable (service suspended) - disabled in the UI.</summary>
    public bool Unavailable { get; set; }
    public string UnavailableNote { get; set; } = "";
    public string Tag { get; set; } = "";
    /// <summary>Which data kinds this target serves.</summary>
    public List<DataKind> Kinds { get; set; } = new() { DataKind.Wardrive };
    /// <summary>
    /// Where the credentials live. Empty = own id. That way
    /// "WDGWars", "WDGWars (aircraft)" and "WDGWars (Mesh)" share one key.
    /// </summary>
    public string CredentialScope { get; set; } = "";

    public string Scope => string.IsNullOrWhiteSpace(CredentialScope) ? Id : CredentialScope;
}
