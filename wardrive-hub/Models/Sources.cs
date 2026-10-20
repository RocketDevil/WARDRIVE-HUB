namespace WardriveHub.Models;

/// <summary>Ein Flugzeug aus dem Decoder (dump1090/readsb oder Mayhem-Log).</summary>
public sealed class AircraftRecord
{
    /// <summary>ICAO-Hex klein (wie dump1090) - fuer die Envelope wird er grossgeschrieben.</summary>
    public string Icao { get; set; } = "";
    public string Callsign { get; set; } = "";
    public double? Lat { get; set; }
    public double? Lon { get; set; }
    public int? AltFt { get; set; }
    public int? SpeedKt { get; set; }
    public int? Heading { get; set; }
    public string Squawk { get; set; } = "";
    public double? Seen { get; set; }
    public int Messages { get; set; } = 1;
    public DateTimeOffset? Observed { get; set; }
    public string Type { get; set; } = "ADSB";

    public bool HasPosition => Lat.HasValue && Lon.HasValue;
}

/// <summary>Ein Mesh-Knoten (MeshCore oder Meshtastic).</summary>
public sealed class MeshNode
{
    public string NodeId { get; set; } = "";
    public string NodeType { get; set; } = "REPEATER";
    public string Name { get; set; } = "";
    public double? Lat { get; set; }
    public double? Lon { get; set; }
    public double? Rssi { get; set; }
    public DateTimeOffset? FirstSeen { get; set; }
    public string Network { get; set; } = "meshcore";
    public string PublicKey { get; set; } = "";
    public string Type { get; set; } = "MESHCORE";

    public bool HasPosition => Lat.HasValue && Lon.HasValue;
}

/// <summary>Ergebnis eines Quellen-Scans.</summary>
public sealed class ScanResult
{
    public int Count { get; set; }
    public int WithPosition { get; set; }
    public string Source { get; set; } = "";
    public string Note { get; set; } = "";
    public DateTimeOffset At { get; set; } = DateTimeOffset.Now;
    public List<AircraftRecord> Aircraft { get; set; } = new();
    public List<MeshNode> Nodes { get; set; } = new();
}

/// <summary>Ein gefundener COM-Port.</summary>
public sealed class SerialPortInfo
{
    public string Port { get; set; } = "";
    public string Name { get; set; } = "";
    public string Description { get; set; } = "";
    public string Vid { get; set; } = "";
    public string Pid { get; set; } = "";
    public string Chip { get; set; } = "";
    public string Hint { get; set; } = "";
    public bool MeshCandidate { get; set; }
    public bool AdsbCandidate { get; set; }
}
