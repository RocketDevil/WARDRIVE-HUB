using WardriveHub.Models;

namespace WardriveHub.Services;

/// <summary>
/// Die Liste der Upload-Ziele. Jedes Ziel hat sein eigenes Format, seine eigenen
/// Credentials und seine eigenen Limits - die Oberlaeche wird daraus erzeugt.
/// </summary>
public static class TargetRegistry
{
    public const string Wigle = "wigle";
    public const string Wdgw = "wdgw";
    public const string Wardrift = "wardrift";
    public const string OpenCellId = "opencellid";
    public const string BeaconDb = "beacondb";
    public const string Thugs = "thugs";
    public const string Wdm = "wdm";
    public const string Wdcc = "wdcc";
    public const string OpenWardrive = "openwardrive";
    public const string Local = "local";
    public const string WdgwAdsb = "wdgw-adsb";
    public const string WdgwMesh = "wdgw-mesh";
    public const string WardriftAdsb = "wardrift-adsb";
    public const string WardriftFile = "wardrift-file";

    public static List<TargetSpec> All() => new()
    {
        new TargetSpec
        {
            Id = Wigle,
            Name = "WiGLE",
            Description = "Der Klassiker. Nimmt die Wigle-1.6-CSV direkt, ohne Konvertierung.",
            Homepage = "https://wigle.net",
            DocsUrl = "https://api.wigle.net/csvFormat.html",
            Format = PayloadFormat.Wigle16,
            AcceptsWigle16 = true,
            Tag = "WiFi/BLE/Zelle",
            MaxBytesPerRequest = 180 * 1024 * 1024,
            Credentials =
            {
                new CredentialField { Key = "apiName", Label = "API Name", Placeholder = "z.B. ABCDE12345", Secret = false,
                    Help = "Unter wigle.net/account -> API Access -> Name", Link = "https://wigle.net/account", LinkLabel = "Zum WiGLE-Account" },
                new CredentialField { Key = "apiToken", Label = "API Token", Placeholder = "der kodierte Token", Secret = true,
                    Help = "Dort steht der Token als 'Encoded for use'", Link = "https://wigle.net/account", LinkLabel = "Zum WiGLE-Account" }
            },
            Options = { "donate" }
        },

        new TargetSpec
        {
            Id = Wdgw,
            Name = "WDGWars",
            Description = "wdgwars.pl - nimmt Wigle 1.6 direkt. Beide Header-Zeilen muessen erhalten bleiben.",
            Homepage = "https://wdgwars.pl",
            DocsUrl = "https://wdgwars.pl/press",
            Format = PayloadFormat.Wigle16,
            AcceptsWigle16 = true,
            Tag = "WiFi/BLE",
            MaxBytesPerRequest = 40 * 1024 * 1024,
            MaxRowsPerRequest = 10_000,
            Options = { "maxFileMb", "maxRows" },
            Credentials =
            {
                new CredentialField { Key = "apiKey", Label = "API Key", Placeholder = "64-stelliger Hex-Key", Secret = true,
                    Help = "Unter wdgwars.pl/profile", Link = "https://wdgwars.pl/profile", LinkLabel = "Zum Profil" }
            }
        },

        new TargetSpec
        {
            Id = Wardrift,
            Name = "Wardrift",
            Description = "wardrift.net - Modus CSV (roh, wie dein Skript) oder JSON (Envelope).",
            Homepage = "https://wardrift.net",
            DocsUrl = "https://wardrift.net",
            Format = PayloadFormat.Wigle16,
            AcceptsWigle16 = true,
            Tag = "WiFi/BLE/Zelle",
            MaxBytesPerRequest = 30 * 1024 * 1024,
            MaxRowsPerRequest = 180_000,
            Options = { "mode", "maxFileMb", "maxRows", "dayBudgetMb" },
            Credentials =
            {
                new CredentialField { Key = "apiKey", Label = "API Key", Placeholder = "wdk_...", Secret = true,
                    Help = "Charakter-Key aus dem Wardrift-Dashboard" }
            }
        },

        new TargetSpec
        {
            Id = OpenCellId,
            Name = "OpenCellID",
            Description = "Nur Mobilfunk-Zellen. Der Converter schreibt daraus mcc,mnc,lac,cellid,lon,lat...",
            Homepage = "https://opencellid.org",
            DocsUrl = "https://opencellid.org/docs/api/upload-csv",
            Format = PayloadFormat.CellId,
            AcceptsWigle16 = false,
            CellOnly = true,
            Tag = "nur Zellen",
            MaxBytesPerRequest = 2 * 1024 * 1024,
            Credentials =
            {
                new CredentialField { Key = "apiKey", Label = "API Key", Placeholder = "OpenCellID Key", Secret = true,
                    Help = "Unter opencellid.org -> Profil", Link = "https://opencellid.org", LinkLabel = "Zum Profil" }
            }
        },

        new TargetSpec
        {
            Id = BeaconDb,
            Name = "beaconDB",
            Description = "Nachfolger von Mozilla MLS. Braucht kein Konto - der Konverter baut die Geo-Items.",
            Homepage = "https://beacondb.net",
            DocsUrl = "https://beacondb.net",
            Format = PayloadFormat.BeaconDb,
            AcceptsWigle16 = false,
            NoAuth = true,
            Tag = "WiFi/BLE/Zelle",
            MaxRowsPerRequest = 20_000,
            Credentials =
            {
                new CredentialField { Key = "userAgent", Label = "User-Agent", Secret = false,
                    Placeholder = "wardrive-hub/1.0 (+mailto:du@example.org)",
                    Help = "beaconDB moechte einen beschreibenden User-Agent" }
            }
        },

        new TargetSpec
        {
            Id = Thugs,
            Name = "THUGS(red) Wardrive",
            Description = "Daenisches Community-Archiv (395k APs). Schwerpunkt Daenemark, dazu Wien und Malmoe - " +
                          "Deutschland ist praktisch leer. Keine Geo-Sperre: deine Daten werden angenommen, " +
                          "erscheinen aber als 'Outside Denmark' ohne Ortsangaben. Fuer ganze CSV-Dateien " +
                          "ist der Web-Uploader (Moderation) gedacht, nicht die Live-API.",
            Homepage = "https://wardrive.thugs.red",
            DocsUrl = "https://wardrive.thugs.red/api",
            Format = PayloadFormat.Thugs,
            AcceptsWigle16 = false,
            Tag = "WiFi - DK-Fokus",
            MaxRowsPerRequest = 500,
            MaxBytesPerRequest = 1024 * 1024,
            Credentials =
            {
                new CredentialField { Key = "token", Label = "Token", Placeholder = "wdrv_...", Secret = true,
                    Help = "Unter wardrive.thugs.red/tokens erzeugen", Link = "https://wardrive.thugs.red/tokens", LinkLabel = "Tokens" }
            }
        },

        new TargetSpec
        {
            Id = Wdm,
            Name = "WarDrivingMapper",
            Description = "wardrivingmapper.com - JSON-Payload, max. 500 Zeilen und 256 KB pro Request.",
            Homepage = "https://wardrivingmapper.com",
            DocsUrl = "https://wardrivingmapper.com/faq",
            Format = PayloadFormat.Wdm,
            AcceptsWigle16 = false,
            Tag = "WiFi",
            MaxRowsPerRequest = 500,
            MaxBytesPerRequest = 256 * 1024,
            Credentials =
            {
                new CredentialField { Key = "apiKey", Label = "API Key", Placeholder = "Base32-Key", Secret = true,
                    Help = "Unter wardrivingmapper.com/dashboard", Link = "https://wardrivingmapper.com/dashboard", LinkLabel = "Dashboard" },
                new CredentialField { Key = "deviceId", Label = "Device-ID", Secret = false, Placeholder = "esp32-marauder",
                    Help = "Freie Kennung fuer dein Geraet" }
            }
        },

        new TargetSpec
        {
            Id = Wdcc,
            Name = "wardriving.cc",
            Description = "Kleine Datenbank, JSON-Array. Token ist optional.",
            Homepage = "https://wardriving.cc",
            DocsUrl = "https://wardriving.cc",
            Format = PayloadFormat.Wdcc,
            AcceptsWigle16 = false,
            Tag = "WiFi/BLE",
            MaxRowsPerRequest = 200,
            Credentials =
            {
                new CredentialField { Key = "token", Label = "Token (optional)", Secret = true, Placeholder = "leer lassen = anonym",
                    Help = "Registrieren unter wardriving.cc/api/register" }
            }
        },

        new TargetSpec
        {
            Id = WdgwAdsb,
            Name = "WDGWars (Flugzeuge)",
            Description = "wdgwars.pl - ADS-B-Flugzeuge ueber die signierte Envelope (HMAC-SHA256). " +
                          "Teilt den API-Key mit dem CSV-Upload. Nur Ziele mit Position werden uebertragen.",
            Homepage = "https://wdgwars.pl",
            DocsUrl = "https://wdgwars.pl/press",
            Format = PayloadFormat.WdgwarsEnvelope,
            AcceptsWigle16 = false,
            CredentialScope = Wdgw,
            Tag = "ADS-B",
            Kinds = new List<DataKind> { DataKind.Adsb },
            MaxRowsPerRequest = 400,
            Credentials = new List<CredentialField>()
        },

        new TargetSpec
        {
            Id = WdgwMesh,
            Name = "WDGWars (Mesh-Nodes)",
            Description = "wdgwars.pl - MeshCore- und Meshtastic-Knoten im Slot 'meshcore_nodes'. " +
                          "Teilt den API-Key mit dem CSV-Upload.",
            Homepage = "https://wdgwars.pl",
            DocsUrl = "https://wdgwars.pl/press",
            Format = PayloadFormat.WdgwarsEnvelope,
            AcceptsWigle16 = false,
            CredentialScope = Wdgw,
            Tag = "Mesh/LoRa",
            Kinds = new List<DataKind> { DataKind.Mesh },
            Credentials = new List<CredentialField>()
        },

        new TargetSpec
        {
            Id = WardriftAdsb,
            Name = "Wardrift (Flugzeuge)",
            Description = "wardrift.net - ADS-B-Flugzeuge als gzip-JSON an /v1/ingest/signals. " +
                          "Teilt den API-Key mit dem CSV-Upload. Gutschrift einmal pro UTC-Tag je Flugzeug.",
            Homepage = "https://wardrift.net",
            DocsUrl = "https://wardrift.net",
            Format = PayloadFormat.AdsbWardrift,
            AcceptsWigle16 = false,
            CredentialScope = Wardrift,
            Tag = "ADS-B",
            Kinds = new List<DataKind> { DataKind.Adsb },
            MaxRowsPerRequest = 5000,
            Credentials = new List<CredentialField>()
        },

        new TargetSpec
        {
            Id = "wardrift-file",
            Name = "Wardrift (Flugzeuge als Datei)",
            Description = "wardrift.net - dump1090-JSON per Multipart an /v1/wardrive/logs. " +
                          "Braucht ein Session-Token (Anmeldung im Wardrift-Portal), nicht den API-Key. " +
                          "Dieselbe Datei laesst sich auch per Drag&Drop im WDGWars-Webformular nutzen.",
            Homepage = "https://wardrift.net",
            DocsUrl = "https://wardrift.net",
            Format = PayloadFormat.Dump1090Json,
            AcceptsWigle16 = false,
            CredentialScope = Wardrift,
            Tag = "ADS-B",
            Kinds = new List<DataKind> { DataKind.Adsb },
            Credentials =
            {
                new CredentialField { Key = "sessionToken", Label = "Session-Token", Placeholder = "Bearer-Token aus dem Portal", Secret = true,
                    Help = "Im Wardrift-Portal nach dem Anmelden - kein API-Key" }
            }
        },

        new TargetSpec
        {
            Id = Local,
            Name = "Lokaler Testserver",
            Description = "Schickt an http://127.0.0.1:8788/hub-upload - zum Ausprobieren, ohne echte Daten zu senden. Start: mock-server.cmd",
            Homepage = "http://127.0.0.1:8788",
            Format = PayloadFormat.Wigle16,
            AcceptsWigle16 = true,
            NoAuth = true,
            Tag = "Test",
            Kinds = new List<DataKind> { DataKind.Wardrive, DataKind.Adsb, DataKind.Mesh },
            Credentials = new List<CredentialField>()
        },

        new TargetSpec
        {
            Id = OpenWardrive,
            Name = "OpenWardrive",
            Description = "Nimmt Wigle-CSV per Multipart. Der Dienst ist derzeit ausser Betrieb.",
            Homepage = "https://openwardrive.com",
            DocsUrl = "https://openwardrive.com",
            Format = PayloadFormat.Wigle16,
            AcceptsWigle16 = true,
            Unavailable = true,
            UnavailableNote = "Service Suspended (HTTP 503)",
            Tag = "WiFi",
            Credentials =
            {
                new CredentialField { Key = "token", Label = "Token", Secret = true }
            }
        }
    };

    public static TargetSpec? Get(string id) => All().FirstOrDefault(t => t.Id == id);
}
