namespace OnlineShop.Modules.Catalog.Infrastructure.Seeding;

internal sealed record DemoVariant(string Sku, string DisplayName, string Options, decimal Price);

internal sealed record DemoProduct(
    string Slug,
    string Name,
    string Type,
    string Brand,
    string[] Categories,
    string Specifications,
    string PhotoId,
    DemoVariant[] Variants,
    string? ModelName = null,
    string? Description = null);

/// <summary>Fictional demo data mirroring the frontend's former sample catalog. Not tied to any real brand.</summary>
internal static class DemoCatalog
{
    public static readonly (string Slug, string Name)[] Brands =
    [
        ("voltix", "Voltix"),
        ("northwave", "Northwave"),
        ("lumora", "Lumora"),
        ("kestrel-audio", "Kestrel Audio"),
        ("orbitron", "Orbitron"),
        ("pixelforge", "Pixelforge"),
        ("arcline", "Arcline"),
        ("tidal-labs", "Tidal Labs"),
    ];

    /// <summary>Parents are listed before their children.</summary>
    public static readonly (string Slug, string Name, string? Parent, int Order)[] Categories =
    [
        ("laptops", "Laptops", null, 10),
        ("phones", "Phones", null, 20),
        ("audio", "Audio", null, 30),
        ("headphones", "Headphones", "audio", 10),
        ("speakers", "Speakers", "audio", 20),
        ("wearables", "Wearables", null, 40),
        ("tvs", "TVs", null, 50),
        ("gaming", "Gaming", null, 60),
        ("cameras", "Cameras", null, 70),
        ("tablets", "Tablets", null, 80),
        ("accessories", "Accessories", null, 90),
    ];

    public static readonly DemoProduct[] Products =
    [
        new("voltix-aero-14-laptop", "Aero 14 Laptop", "LAPTOP", "voltix", ["laptops"],
            """{"cpu":"8-core 3.8 GHz","screen_size_in":14,"os":"windows","weight_g":1350,"battery_wh":72}""",
            "1496181133206-80ce9b88a853",
            [
                new("VX-AERO14-16-512-SLV", "16 GB / 512 GB / Silver", """{"ram_gb":16,"storage_gb":512,"color":"Silver"}""", 1249m),
                new("VX-AERO14-32-1TB-GRP", "32 GB / 1 TB / Graphite", """{"ram_gb":32,"storage_gb":1024,"color":"Graphite"}""", 1549m),
            ],
            "Aero 14",
            "A light 14-inch laptop with all-day battery life and a bright display."),
        new("northwave-nova-x-smartphone", "Nova X Smartphone, 6.5\" OLED", "SMARTPHONE", "northwave", ["phones"],
            """{"screen_size_in":6.5,"os":"android","battery_mah":4800,"camera_mp":50,"has_5g":true}""",
            "1511707171634-5f897ff02aa9",
            [
                new("NW-NOVAX-128-BLK", "128 GB / Black", """{"storage_gb":128,"color":"Black"}""", 699m),
                new("NW-NOVAX-256-BLK", "256 GB / Black", """{"storage_gb":256,"color":"Black"}""", 799m),
                new("NW-NOVAX-256-BLU", "256 GB / Blue", """{"storage_gb":256,"color":"Blue"}""", 799m),
            ],
            "Nova X"),
        new("kestrel-audio-studio-anc-headphones", "Studio ANC Wireless Over-Ear Headphones", "HEADPHONES", "kestrel-audio",
            ["audio", "headphones"],
            """{"form_factor":"over_ear","wireless":true,"noise_cancelling":true,"battery_hours":40}""",
            "1585298723682-7115561c51b7",
            [
                new("KA-STUDIO-ANC-BLK", "Black", """{"color":"Black"}""", 249.99m),
                new("KA-STUDIO-ANC-SND", "Sand", """{"color":"Sand"}""", 249.99m),
            ]),
        new("lumora-pulse-2-smartwatch", "Pulse 2 Smartwatch with Heart-Rate and GPS", "GENERIC", "lumora", ["wearables"],
            "{}",
            "1546868871-7041f2a55e12",
            [new("LM-PULSE2-BLK", "Black", """{"color":"Black"}""", 329m)]),
        new("orbitron-boom-portable-speaker", "Boom Go Portable Bluetooth Speaker, Waterproof", "ACCESSORY", "orbitron",
            ["audio", "speakers"],
            """{"accessory_type":"speaker","wireless":true}""",
            "1545454675-3531b543be5d",
            [
                new("OR-BOOMGO-RED", "Red", """{"color":"Red"}""", 129.50m),
                new("OR-BOOMGO-TEAL", "Teal", """{"color":"Teal"}""", 129.50m),
            ]),
        new("pixelforge-slate-11-tablet", "Slate 11 Tablet, Wi-Fi, with Stylus", "TABLET", "pixelforge", ["tablets"],
            """{"screen_size_in":11,"os":"android","battery_mah":8000,"cellular":false}""",
            "1544244015-0df4b3ffc6b0",
            [
                new("PF-SLATE11-128", "128 GB", """{"storage_gb":128}""", 549m),
                new("PF-SLATE11-256", "256 GB", """{"storage_gb":256}""", 649m),
            ]),
        new("arcline-glide-wireless-mouse", "Glide Wireless Mouse, Silent Clicks", "ACCESSORY", "arcline", ["accessories"],
            """{"accessory_type":"mouse","wireless":true,"connector":"USB-C receiver"}""",
            "1527864550417-7fd91fc51a46",
            [new("AR-GLIDE-MOUSE", "Standard", "{}", 34.99m)]),
        new("arcline-flat-keys-keyboard", "Flat Keys Slim Wireless Keyboard", "ACCESSORY", "arcline", ["accessories"],
            """{"accessory_type":"keyboard","wireless":true}""",
            "1587829741301-dc798b83add3",
            [
                new("AR-FLATKEYS-GRY", "Grey", """{"color":"Grey"}""", 79m),
                new("AR-FLATKEYS-WHT", "White", """{"color":"White"}""", 79m),
            ]),
        new("tidal-labs-view-27-monitor", "View 27\" 5K Monitor", "MONITOR", "tidal-labs", ["accessories"],
            """{"screen_size_in":27,"resolution":"5120x2880","refresh_rate_hz":60,"panel_type":"ips"}""",
            "1527443224154-c4a3942d3acf",
            [new("TL-VIEW27-5K", "Standard", "{}", 1299m)]),
        new("kestrel-audio-buds-pro", "Buds Pro True Wireless Earbuds with Charging Case", "HEADPHONES", "kestrel-audio",
            ["audio", "headphones"],
            """{"form_factor":"in_ear","wireless":true,"noise_cancelling":true,"battery_hours":30}""",
            "1600294037681-c80b4cb5b434",
            [new("KA-BUDS-PRO", "Standard", "{}", 159m)]),
        new("kestrel-audio-classic-wired", "Classic Wired On-Ear Headphones", "HEADPHONES", "kestrel-audio", ["audio", "headphones"],
            """{"form_factor":"on_ear","wireless":false}""",
            "1583394838336-acd977736f90",
            [new("KA-CLASSIC-WIRED", "Standard", "{}", 59m)]),
        new("lumora-band-lite", "Band Lite Fitness Watch, Sleep Tracking", "GENERIC", "lumora", ["wearables"],
            "{}",
            "1523275335684-37898b6baf30",
            [
                new("LM-BANDLITE-WHT", "White", """{"color":"White"}""", 89m),
                new("LM-BANDLITE-BLK", "Black", """{"color":"Black"}""", 89m),
            ]),
    ];
}
