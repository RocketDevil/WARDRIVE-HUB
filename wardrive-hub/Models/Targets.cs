namespace WardriveHub.Models;

/// <summary>
/// Wie die Nutzdaten fuer ein Ziel aufbereitet werden.
/// "wigle16" ist das kanonische Format - fast jede Datenbank nimmt es direkt.
/// Alles andere erzeugt der Background-Converter.
/// </summary>
public enum PayloadFormat
{
    /// <summary>WiGLE 1.6 CSV (zwei Header-Zeilen) - kanonisch.</summary>
    Wigle16,
    /// <summary>Legacy WiGLE v1 (WigleFi,TestDate,Time,...).</summary>
    Wigle1,
    /// <summary>OpenCellID Cell-CSV (mcc,mnc,lac,cellid,lon,lat,...).</summary>
    CellId,
    /// <summary>beaconDB /v2/geosubmit JSON (items[]).</summary>
    BeaconDb,
    /// <summary>THUGS(red) /api/v1/ingest JSON (observations[]).</summary>
    Thugs,
    /// <summary>WarDrivingMapper /api/v1/scans JSON (records[]).</summary>
    Wdm,
    /// <summary>wardriving.cc /api/captures JSON (Array).</summary>
    Wdcc,
    /// <summary>Wardrift /v1/ingest/signals JSON (Envelope mit items[]).</summary>
    WardriftJson,
    /// <summary>dump1090-fa JSON (das Format des WDGWars-Webformulars).</summary>
    Dump1090Json,
    /// <summary>Wardrift (Flugzeuge) - gzip JSON an /v1/ingest/signals.</summary>
    AdsbWardrift,
    /// <summary>WDGWars signed envelope (HMAC-SHA256) fuer Flugzeuge oder Mesh-Nodes.</summary>
    WdgwarsEnvelope,
    /// <summary>Unveraendert die Original-Datei des Tracks.</summary>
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
    /// <summary>Payload-Format, das der Background-Converter erzeugt.</summary>
    public PayloadFormat Format { get; set; } = PayloadFormat.Wigle16;
    /// <summary>Accepts Wigle 1.6 CSV direkt (ohne Konvertierung).</summary>
    public bool AcceptsWigle16 { get; set; } = true;
    public bool NoAuth { get; set; }
    public List<CredentialField> Credentials { get; set; } = new();
    public List<string> Options { get; set; } = new();
    /// <summary>Maximale Zeilen pro Request (0 = kein Limit).</summary>
    public int MaxRowsPerRequest { get; set; }
    /// <summary>Maximale Bytes pro Request (0 = kein Limit).</summary>
    public int MaxBytesPerRequest { get; set; }
    /// <summary>Nur Zellen-/GSM-Daten sinnvoll.</summary>
    public bool CellOnly { get; set; }
    /// <summary>Derzeit nicht erreichbar (Service ausgesetzt) - in der UI deaktiviert.</summary>
    public bool Unavailable { get; set; }
    public string UnavailableNote { get; set; } = "";
    public string Tag { get; set; } = "";
    /// <summary>Welche Datenarten dieses Ziel bedient.</summary>
    public List<DataKind> Kinds { get; set; } = new() { DataKind.Wardrive };
    /// <summary>
    /// Wo die Credentials liegen. Leer = eigene Id. So teilen sich
    /// "WDGWars", "WDGWars (Flugzeuge)" und "WDGWars (Mesh)" denselben Key.
    /// </summary>
    public string CredentialScope { get; set; } = "";

    public string Scope => string.IsNullOrWhiteSpace(CredentialScope) ? Id : CredentialScope;
}
