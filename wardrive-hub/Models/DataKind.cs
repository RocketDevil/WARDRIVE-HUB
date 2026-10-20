namespace WardriveHub.Models;

/// <summary>Datenart - trennt die drei Welten in Oberflaeche, Karte und Upload.</summary>
public enum DataKind
{
    /// <summary>WiFi/BLE/Cell-CSV (Wigle).</summary>
    Wardrive = 0,
    /// <summary>Flugzeuge (ADS-B / dump1090 / readsb).</summary>
    Adsb = 1,
    /// <summary>LoRa-Mesh-Knoten (MeshCore / Meshtastic).</summary>
    Mesh = 2
}

public static class DataKinds
{
    public static DataKind All => DataKind.Wardrive;

    public static string Label(this DataKind kind) => kind switch
    {
        DataKind.Wardrive => "Wardrive",
        DataKind.Adsb => "ADS-B",
        DataKind.Mesh => "Mesh / LoRa",
        _ => kind.ToString()
    };

    public static string Icon(this DataKind kind) => kind switch
    {
        DataKind.Wardrive => "\U0001F4F6",
        DataKind.Adsb => "\u2708",
        DataKind.Mesh => "\U0001F4E1",
        _ => ""
    };

    public static bool TryParse(string? s, out DataKind kind)
    {
        foreach (var k in new[] { DataKind.Wardrive, DataKind.Adsb, DataKind.Mesh })
        {
            if (string.Equals(k.Label(), s, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(k.ToString(), s, StringComparison.OrdinalIgnoreCase))
            {
                kind = k;
                return true;
            }
        }
        kind = DataKind.Wardrive;
        return false;
    }
}
