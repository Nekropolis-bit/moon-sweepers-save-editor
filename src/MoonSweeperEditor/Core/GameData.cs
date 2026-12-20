namespace MoonSweeperEditor.Core;

/// <summary>IsNew: added by game version 1.1, so not offered for older saves.</summary>
public sealed record ToolInfo(string Id, string En, string De, bool Upgradable, bool AlwaysOwned, bool IsNew = false)
{
    public string Name => Loc.Instance.Language == UiLanguage.German ? De : En;
}

/// <summary>
/// A node of the upgrade tree. Category is a Loc key. Max is the game's highest level; it lowers anything above when
/// loading. IsNew: added by game version 1.1.
/// </summary>
public sealed record NodeInfo(string Id, string Category, string En, string De, int Max, bool IsNew = false)
{
    public string Name => Loc.Instance.Language == UiLanguage.German ? De : En;
}

/// <summary>A research project of game version 1.1. Material is a Loc key; Needs lists the projects that come first.</summary>
public sealed record ResearchInfo(string Id, string Material, string En, string De, string InfoEn, string InfoDe, params string[] Needs)
{
    public string Name => Loc.Instance.Language == UiLanguage.German ? De : En;
    public string Info => Loc.Instance.Language == UiLanguage.German ? InfoDe : InfoEn;
}

/// <summary>
/// A vehicle type. Vehicles without a hopper (crew transport, dirt bike) have no hopper, suction or unload upgrades;
/// the Leviathan has no upgrades at all.
/// </summary>
public sealed record VehicleKind(int Id, string En, string De, bool HasHopper, bool HasUpgrades = true)
{
    public string Name => Loc.Instance.Language == UiLanguage.German ? De : En;
}

/// <summary>
/// A type of placed object (the game's "structure kind"). CanDelete: removing it was checked against saves
/// from the game, i.e. everything the game stores for it is known and removed with it.
/// </summary>
public sealed record ObjectKind(int Id, string En, string De, bool CanDelete)
{
    public string Name => Loc.Instance.Language == UiLanguage.German ? De : En;
}

/// <summary>A per-vehicle upgrade. Max is the game's highest level; NeedsHopper: only on vehicles with a hopper.</summary>
public sealed record VehicleUpgradeInfo(string Id, string En, string De, int Max, bool NeedsHopper)
{
    public string Name => Loc.Instance.Language == UiLanguage.German ? De : En;
}

/// <summary>Something a research project unlocks, with its icon.</summary>
public sealed record UnlockItem(string Icon, string Name);

/// <summary>Ids taken from the game's string literals (global-metadata.dat).</summary>
public static class GameData
{
    public const int MaxToolLevel = 3;
    public const int MinToolLevel = 0; // no container upgrade

    public static readonly IReadOnlyList<ToolInfo> Tools =
    [
        new("toothbrush", "Toothbrush", "Zahnbürste", true, true),
        new("nailbrush", "Nail brush", "Nagelbürste", true, false),
        new("hand_brush", "Hand brush", "Handfeger", true, false),
        new("household_broom", "Household broom", "Haushaltsbesen", true, false),
        new("wide_broom", "Wide broom", "Breiter Besen", true, false),
        new("extra_wide_broom", "Extra wide broom", "Extra breiter Besen", true, false),
        new("building_tool", "Building tool", "Bauwerkzeug", false, false),
        new("angled_edge_brush", "Angle Vacuum", "Winkelsauger", true, false, true),
        new("telescopic_brush", "Telescopic brush", "Teleskopbürste", true, false, true),
        new("handheld_vacuum", "Hand vacuum Mk I", "Handsauger Mk I", true, false, true),
        new("handheld_vacuum_mk2", "Hand vacuum Mk II", "Handsauger Mk II", true, false, true),
        new("robot_controller", "Robot Controller", "Robotersteuerung", false, false, true),
    ];

    public static readonly IReadOnlyList<NodeInfo> Nodes =
    [
        new("clean.width", "CatClean", "Wide Heads", "Breite Köpfe", 3),
        new("clean.depth", "CatClean", "Deep Heads", "Tiefe Köpfe", 2),
        new("clean.reach", "CatClean", "Long Reach", "Lange Reichweite", 2),
        new("clean.surge", "CatClean", "Surge Heads", "Hochleistungsköpfe", 1),
        new("clean.compactor", "CatClean", "Dust Compactor", "Staubverdichter", 3),
        new("clean.autopack", "CatClean", "Auto-Packer", "Auto-Packer", 1),
        new("eco.payout", "CatEco", "Market Contracts", "Marktverträge", 3),
        new("eco.bounty", "CatEco", "Region Bounty", "Abschnittsprämie", 2),
        new("eco.discount", "CatEco", "Supplier Network", "Lieferantennetz", 2),
        new("eco.exchange", "CatEco", "Lunar Exchange", "Mondbörse", 1),
        new("gear.belt", "CatGear", "Tool Belt", "Werkzeuggürtel", 5),
        new("gear.boots", "CatGear", "Gravity Boots", "Schwerkraftstiefel", 1),
        new("gear.jetpack", "CatGear", "Jetpack", "Jetpack", 3),
        new("gear.nightvision", "CatGear", "Night Vision Goggles", "Nachtsichtbrille", 1),
        new("suit.stride", "CatSuit", "Servo Stride", "Servo-Schritt", 3),
        new("suit.jump", "CatSuit", "Lunar Leap", "Mondsprung", 2),
        new("suit.lamp", "CatSuit", "Helmet Lamp", "Helmlampe", 4),
        new("suit.exo", "CatSuit", "Exo Frame", "Exo-Rahmen", 1),
        new("logi.transfer", "CatLogi", "Rapid Transfer", "Schnelltransfer", 3),
        new("logi.tether", "CatLogi", "Capsule Tether", "Kapselleine", 2),
        new("logi.throw", "CatLogi", "Throw Assist", "Wurfhilfe", 2),
        new("logi.express", "CatLogi", "Express Dock", "Express-Dock", 1),
        new("logi.belts", "CatLogi", "Belt Motors", "Bandmotoren", 7, true),
        new("suit.pack", "CatSuit", "Backpack", "Rucksack", 3, true),
        new("gear.minimap", "CatGear", "Minimap", "Minikarte", 1, true),
    ];

    // Vehicle type ids as stored in the save (also in the hopper key "garage/<garage>/<kind>/<owner>").
    // Names are the game's own English and German texts.
    public static readonly IReadOnlyList<VehicleKind> VehicleKinds =
    [
        new(0, "Push sweeper", "Handkehrmaschine", true),
        new(1, "Ride-on sweeper", "Aufsitzkehrmaschine", true),
        new(3, "Moon dirt bike", "Mond-Dirtbike", false),
        new(4, "Crew transport", "Crew-Transporter", false),
        new(9, "Crater crawler", "Kraterraupe", true),
        new(20, "Lunar sweeper", "Mondkehrmaschine", true),
        new(21, "Mega vacuum rover", "Mega-Saugrover", true),
        new(22, "Leviathan", "Leviathan", true, false),
    ];

    // Per-vehicle upgrades in the order the save stores their levels (the save has no ids, only this order;
    // the ids here are for the editor only). Max levels checked on fully upgraded vehicles in the game.
    public static readonly IReadOnlyList<VehicleUpgradeInfo> VehicleUpgrades =
    [
        new("vehicle.motor", "Tuned Motors", "Getunte Motoren", 3, false),
        new("vehicle.hopper", "Big Hopper", "Großer Bunker", 3, true),
        new("vehicle.turbo", "Turbo Kit", "Turbo-Kit", 2, false),
        new("vehicle.cruise", "Cruise Control", "Tempomat", 1, false),
        new("vehicle.sweepers", "Suction Control", "Saugregelung", 3, true),
        new("vehicle.unload", "Quick Release", "Schnellentleerung", 2, true),
        new("vehicle.lights", "Floodlights", "Flutlichter", 2, false),
    ];

    // Research projects in the game's order, with its own English and German texts.
    public static readonly IReadOnlyList<ResearchInfo> Research =
    [
        new("brushes", "MatDust", "Brushes", "Bürsten",
            "The hand brush at the supply wall.", "Der Handfeger an der Ausrüstungswand."),
        new("brooms", "MatDust", "Brooms", "Besen",
            "The Angle Vacuum and the household broom, a fourth quick slot, and deeper, longer-reaching heads.", "Der Winkelsauger und der Haushaltsbesen, ein vierter Schnellslot und tiefere Köpfe mit mehr Reichweite.", "brushes"),
        new("packaging", "MatDust", "Packaging", "Verpackung",
            "The packager: capsules belted to the Collector. Capsule Tether, Throw Assist and a second row in the Backpack.", "Der Verpacker: Kapseln per Band zum Sammler. Kapselleine, Wurfhilfe und eine zweite Reihe im Rucksack.", "brushes"),
        new("decks", "MatDust", "Decks and deck walls", "Fundamente und Mauern",
            "Taller decks, ramps and stairs, and walls along them: a real base.", "Höhere Fundamente, Rampen, Treppen und Mauern drumherum: eine echte Basis.", "brushes"),
        new("suit1", "MatDust", "Suit kit I", "Anzug-Kit I",
            "Lunar Leap, the jetpack, gravity boots, a brighter lamp and night vision: over craters and through the lunar night.", "Mondsprung, das Jetpack, Schwerkraftstiefel, eine hellere Lampe und Nachtsicht: über Krater hinweg und durch die Mondnacht.", "brooms"),
        new("junctions", "MatDust", "Belt junctions", "Bandknoten",
            "The splitter, the merger and Mk 2 belts: one belt feeds two intakes.", "Der Verteiler, der Zusammenführer und Mk-2-Bänder: Ein Band versorgt zwei Einlässe.", "packaging"),
        new("robots1", "MatDust", "Robot vacuum Mk I", "Saugroboter Mk I",
            "The first robot vacuum and the Robot Controller.", "Der erste Saugroboter und die Robotersteuerung.", "packaging"),
        new("garage", "MatDust", "Garage", "Garage",
            "The garage, the first dust collector, the push sweeper and the first upgrade of every vehicle.", "Die Garage, der erste Staubsammler, die Handkehrmaschine und das erste Upgrade für jedes Fahrzeug.", "brooms"),
        new("market1", "MatDust", "Market access", "Marktzugang",
            "Supplier Network and Region Bounty: cheaper purchases, and a bonus for every region cleaned.", "Lieferantennetz und Abschnittsprämie: günstigere Einkäufe und ein Bonus für jeden gereinigten Abschnitt.", "packaging"),
        new("widebrooms", "MatDust", "Wide broom", "Breitbesen",
            "The wide broom and a fifth quick slot.", "Der Breitbesen und ein fünfter Schnellslot.", "brooms", "packaging"),
        new("extrawide", "MatDust", "Extra wide broom", "Extra-Breitbesen",
            "The extra wide broom and a third row in the Backpack.", "Der Extra-Breitbesen und eine dritte Reihe im Rucksack.", "widebrooms"),
        new("energy", "MatDust", "Energy", "Energie",
            "Generate power with solar posts, connect machines with power poles and store spare power in batteries.", "Erzeuge Strom mit Solarmasten, verbinde Maschinen über Strommasten und speichere überschüssige Energie in Batterien.", "packaging"),
        new("chamber", "MatDust", "Pressure chamber", "Druckkammer",
            "Make moon sand from dust.", "Stelle Mondsand aus Staub her.", "junctions", "energy"),
        new("rideon", "MatDust", "Ride-on sweeper", "Aufsitzkehrmaschine",
            "The ride-on sweeper.", "Die Aufsitzkehrmaschine.", "garage"),
        new("robots2", "MatDust", "Robot vacuum Mk II", "Saugroboter Mk II",
            "Robot vacuum Mk II and Mk 3 belts.", "Der Saugroboter Mk II und Mk-3-Bänder.", "robots1", "junctions"),
        new("solartwin", "MatSand", "Solar twin (M)", "Solarzwilling (M)",
            "A larger solar panel for the factory.", "Ein größeres Solarmodul für die Fabrik.", "chamber"),
        new("containers2", "MatSand", "Compressed containers", "Verdichtete Behälter",
            "Each tool's second container upgrade, and Dust Compactor I and II: fewer trips.", "Das zweite Behälter-Upgrade für jedes Werkzeug und Staubverdichter I und II: weniger Laufwege.", "brooms", "chamber"),
        new("collector2", "MatSand", "Dust collector Mk 2", "Staubsammler Mk 2",
            "Two silos for unloading vehicles.", "Zwei Silos zum Entladen von Fahrzeugen.", "garage", "containers2"),
        new("press", "MatSand", "Stone press", "Steinpresse",
            "The stone press: blocks of moon stone, worth far more than dust.", "Die Steinpresse: Mondsteinblöcke, viel mehr wert als Staub.", "solartwin"),
        new("buildkit", "MatSand", "Shaped decks and building walls", "Formfundamente und Gebäudewände",
            "Shaped decks and building walls with windows and doors: buildings, not just pads.", "Formfundamente und Gebäudewände mit Fenstern und Türen: echte Gebäude statt nur Plattformen.", "decks", "chamber"),
        new("catwalks1", "MatSand", "Catwalks", "Stahlstege",
            "Catwalks and their supports, over the factory.", "Stahlstege und ihre Stützen, über der Fabrik.", "buildkit"),
        new("transport", "MatSand", "Dirt bike and crew transport", "Dirtbike und Crew-Transporter",
            "The moon dirt bike and the crew transport.", "Das Mond-Dirtbike und der Crew-Transporter.", "rideon", "chamber"),
        new("junctions3", "MatSand", "Three-way junctions", "3-Wege-Knoten",
            "The three-way splitter and merger, and Mk 4 belts: one line feeds three machines.", "Der 3-Wege-Verteiler, der 3-Wege-Zusammenführer und Mk-4-Bänder: Eine Linie versorgt drei Maschinen.", "robots2", "chamber"),
        new("telescopic", "MatStone", "Telescopic brush", "Teleskopbürste",
            "The telescopic brush, a sixth quick slot and Surge Heads.", "Die Teleskopbürste, ein sechster Schnellslot und Hochleistungsköpfe.", "extrawide", "press"),
        new("levels", "MatStone", "Floors, stairs and bridges", "Stockwerke, Treppen und Brücken",
            "Upper floors, the roof, stilts, stairs and catwalk bridges: bases on several levels.", "Obergeschosse, das Dach, Stelzen, Treppen und Stahlsteg-Brücken: Basen auf mehreren Ebenen.", "buildkit", "catwalks1", "press"),
        new("sorter", "MatStone", "Dynamic junctions", "Dynamische Bandknoten",
            "Filter items at splitter outputs and merger inputs. Unlocks both sizes and Mk 5 belts.", "Filtere Gegenstände an den Ausgängen der Verteiler und den Eingängen der Zusammenführer. Schaltet beide Größen und Mk-5-Bänder frei.", "junctions3", "press"),
        new("lunar", "MatStone", "Lunar sweeper", "Mondkehrmaschine",
            "The lunar sweeper, and the second upgrade of every vehicle.", "Die Mondkehrmaschine und das zweite Upgrade für jedes Fahrzeug.", "rideon", "telescopic"),
        new("solartracker", "MatStone", "Solar tracker (L)", "Solartracker (L)",
            "The solar tracker follows the sun.", "Der Solartracker folgt dem Sonnenstand.", "solartwin", "press"),
        new("crusher", "MatStone", "Crusher", "Brecher",
            "The crusher makes gravel and refined stone.", "Der Brecher produziert Steinkies und veredelten Stein.", "sorter", "solartracker"),
        new("storage", "MatGravel", "Storage silo", "Lagersilo",
            "The storage silo: goods held through the night, or kept for later.", "Das Lagersilo: Waren über Nacht lagern oder für später aufheben.", "junctions3", "crusher"),
        new("prohandling", "MatGravel", "Dense containers", "Dichte Behälter",
            "Each tool's third container upgrade, Dust Compactor III, the Auto-Packer and the Express Dock.", "Das dritte Behälter-Upgrade für jedes Werkzeug, Staubverdichter III, der Auto-Packer und das Express-Dock.", "containers2", "storage"),
        new("handvac", "MatGravel", "Hand vacuum Mk I", "Handsauger Mk I",
            "", "", "telescopic", "crusher"),
        new("handvac2", "MatGravel", "Hand vacuum Mk II", "Handsauger Mk II",
            "", "", "handvac"),
        new("exchange", "MatGravel", "Lunar Exchange", "Mondbörse",
            "The Lunar Exchange: a better price for every launch.", "Die Mondbörse: ein besserer Preis für jeden Start.", "market1", "crusher"),
        new("furnace", "MatGravel", "Furnace", "Schmelzofen",
            "The furnace: lunar glass.", "Der Schmelzofen: Mondglas.", "storage"),
        new("suit2", "MatGlass", "Suit kit II", "Anzug-Kit II",
            "One more second of jetpack fuel, the best helmet lamp and a fourth row in the Backpack.", "Eine Sekunde mehr Jetpack-Flugzeit, die beste Helmlampe und eine vierte Reihe im Rucksack.", "suit1", "extrawide", "furnace"),
        new("forming", "MatGlass", "Forming press", "Formpresse",
            "The forming press: glass panels.", "Die Formpresse: Glasscheiben.", "furnace"),
        new("mega", "MatGlass", "Mega vacuum rover", "Mega-Saugrover",
            "The mega vacuum rover.", "Der Mega-Saugrover.", "lunar", "furnace"),
        new("tuning3", "MatGlass", "Vehicle tuning III", "Fahrzeugtuning III",
            "The third upgrade of tuned motors, the big hopper and suction control, on every vehicle that has them.", "Das dritte Upgrade für getunte Motoren, großen Bunker und Saugregelung, an jedem Fahrzeug, das sie hat.", "mega"),
        new("joonas", "MatGlass", "J.O.O.N.A.S. and the catcher", "J.O.O.N.A.S. und der Kapselfänger",
            "J.O.O.N.A.S., the capsule catcher and Mk 6 belts.", "J.O.O.N.A.S., der Kapselfänger und Mk-6-Bänder.", "robots2", "sorter", "forming"),
        new("finishes", "MatPanels", "Deck finishes", "Fundament-Stile",
            "Four deck finishes: diamond plate, grating, lit and hazard stripes.", "Vier Fundament-Stile: Riffelblech, Gitterrost, beleuchtet und Warnstreifen.", "decks", "forming"),
        new("exo", "MatPanels", "Exo-frame", "Exo-Rahmen",
            "The Exo Frame and one more second of jetpack fuel.", "Das Exoskelett und eine Sekunde mehr Jetpack-Flugzeit.", "suit2", "forming"),
        new("express", "MatPanels", "Express belts", "Express-Bänder",
            "Mk 7 belts.", "Mk-7-Bänder.", "joonas", "forming"),
        new("hyper", "MatPanels", "Hyper belts", "Hyper-Bänder",
            "Mk 8 belts: 480 capsules a minute.", "Mk-8-Bänder: 480 Kapseln pro Minute.", "express"),
        new("crawler", "MatPanels", "Crater crawler", "Kraterraupe",
            "The crater crawler.", "Die Kraterraupe.", "mega", "collector2", "forming"),
        new("leviathan", "MatPanels", "Leviathan", "Leviathan",
            "", "", "crawler"),
        new("satellite", "MatPanels", "R.O.N.I", "R.O.N.I",
            "R.O.N.I cleans one hex at a time.", "R.O.N.I reinigt ein Hexfeld nach dem anderen.", "express"),
    ];

    // What each project unlocks, as the game lists it: tool, node (upgrade:levels), structure, vehicle, vupgrade (vehicle
    // upgrades of a level), container (tool container level), kit (building parts), style (deck finishes).
    static readonly IReadOnlyDictionary<string, string> ResearchUnlocks = new Dictionary<string, string>
    {
        ["brushes"] = "tool:hand_brush",
        ["brooms"] = "tool:angled_edge_brush tool:household_broom node:gear.belt:3 node:clean.depth:1-2 node:clean.reach:1-2",
        ["packaging"] = "structure:10 node:logi.tether:1-2 node:logi.throw:1-2 node:suit.pack:1",
        ["decks"] = "kit:F2 kit:W1",
        ["suit1"] = "node:suit.jump:1-2 node:gear.jetpack:1 node:gear.boots:1 node:suit.lamp:2-3 node:gear.nightvision:1",
        ["junctions"] = "structure:11 structure:12 node:logi.belts:1",
        ["robots1"] = "structure:91 tool:robot_controller",
        ["garage"] = "structure:98 vehicle:0 vupgrade:*:*:1",
        ["market1"] = "node:eco.discount:1-2 node:eco.bounty:1-2",
        ["widebrooms"] = "tool:wide_broom node:gear.belt:4",
        ["extrawide"] = "tool:extra_wide_broom node:suit.pack:2",
        ["energy"] = "structure:93 structure:214 structure:215",
        ["chamber"] = "structure:96",
        ["rideon"] = "vehicle:1",
        ["robots2"] = "structure:92 node:logi.belts:2",
        ["solartwin"] = "structure:94",
        ["containers2"] = "container:*:2 node:clean.compactor:1-2",
        ["collector2"] = "structure:213",
        ["press"] = "structure:97",
        ["buildkit"] = "kit:F3 kit:W2 structure:85 structure:86 structure:113",
        ["catwalks1"] = "kit:C1",
        ["transport"] = "vehicle:3 vehicle:4",
        ["junctions3"] = "structure:199 structure:200 node:logi.belts:3",
        ["telescopic"] = "tool:telescopic_brush node:gear.belt:5 node:clean.surge:1",
        ["levels"] = "kit:B kit:F4 kit:C2",
        ["sorter"] = "structure:201 node:logi.belts:4",
        ["lunar"] = "vehicle:20 vupgrade:*:*:2",
        ["solartracker"] = "structure:95",
        ["crusher"] = "structure:194",
        ["storage"] = "structure:202",
        ["prohandling"] = "container:*:3 node:clean.compactor:3 node:clean.autopack:1 node:logi.express:1",
        ["handvac"] = "tool:handheld_vacuum",
        ["handvac2"] = "tool:handheld_vacuum_mk2",
        ["exchange"] = "node:eco.exchange:1",
        ["furnace"] = "structure:195",
        ["suit2"] = "node:gear.jetpack:2 node:suit.lamp:4 node:suit.pack:3",
        ["forming"] = "structure:196",
        ["mega"] = "vehicle:21",
        ["tuning3"] = "vupgrade:*:*:3",
        ["joonas"] = "structure:99 structure:100 node:logi.belts:5",
        ["finishes"] = "style:1-4",
        ["exo"] = "node:suit.exo:1 node:gear.jetpack:3",
        ["express"] = "node:logi.belts:6",
        ["hyper"] = "node:logi.belts:7",
        ["crawler"] = "vehicle:9",
        ["leviathan"] = "vehicle:22",
        ["satellite"] = "structure:197",
    };

    /// <summary>The unlocked things that have a name of their own; building parts are in the project's description.</summary>
    public static IReadOnlyList<UnlockItem> UnlocksOf(string project)
    {
        var items = new List<UnlockItem>();
        foreach (string token in ResearchUnlocks.GetValueOrDefault(project, "").Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            string[] p = token.Split(':');
            switch (p[0])
            {
                case "tool": items.Add(new(GameArt.ToolIcon(p[1]), ToolName(p[1]))); break;
                case "node": items.Add(new(GameArt.NodeIcon(p[1]), NodeName(p[1]) + (NodeMax(p[1]) > 1 ? " " + p[2].Replace('-', '–') : ""))); break;
                case "structure" when FindObjectKind(int.Parse(p[1])) is { } kind: items.Add(new(GameArt.ObjectIcon(kind.Id), kind.Name)); break;
                case "vehicle" when FindVehicleKind(int.Parse(p[1])) is { } vehicle: items.Add(new(GameArt.VehicleIcon(vehicle.Id), vehicle.Name)); break;
                case "vupgrade": items.Add(new("upgrades", Loc.T("UnlockVehicles", p[3]))); break;
                case "container": items.Add(new("silo", Loc.T("UnlockContainers", p[2]))); break;
            }
        }
        return items;
    }

    /// <summary>The upgrades a project unlocks, each with the highest level it unlocks.</summary>
    public static IEnumerable<(string Id, int Level)> NodeLevelsOf(string project) =>
        ResearchUnlocks.GetValueOrDefault(project, "").Split(' ').Where(t => t.StartsWith("node:", StringComparison.Ordinal))
            .Select(t => t.Split(':')).Select(p => (p[1], int.Parse(p[2].Split('-')[^1])));

    public static VehicleKind? FindVehicleKind(int id) => VehicleKinds.FirstOrDefault(k => k.Id == id);

    // Structure kinds as stored in the save (last int32 of each placed object). Values are the game's own
    // constants (JoonasKind = 99, SolarTrackerKind = 95, ...), names its English and German texts.
    // Removable: kinds whose whole state is the object record, canisters "<name>/<id>" and robot_poses.moon.
    // Solar panels, presses, pressure chambers and capsule catchers also have lists behind the block
    // (not handled yet); the garage owns the vehicles.
    public static readonly IReadOnlyList<ObjectKind> ObjectKinds =
    [
        new(10, "Packager", "Verpacker", true),
        new(11, "Splitter", "Verteiler", false),
        new(12, "Merger", "Zusammenführer", false),
        new(91, "Robot vacuum Mk I", "Saugroboter Mk I", true),
        new(92, "Robot vacuum Mk II", "Saugroboter Mk II", true),
        new(93, "Solar post", "Solarmast", false),
        new(94, "Solar twin", "Solarzwilling", false),
        new(95, "Solar tracker", "Solartracker", false),
        new(96, "Pressure chamber", "Druckkammer", false),
        new(97, "Stone press", "Steinpresse", false),
        new(98, "Garage", "Garage", false),
        new(99, "J.O.O.N.A.S.", "J.O.O.N.A.S.", true),
        new(100, "Capsule catcher", "Kapselfänger", false),
        new(193, "Pinball", "Flipper", false),
        new(194, "Crusher", "Brecher", false),
        new(195, "Furnace", "Schmelzofen", false),
        new(196, "Forming press", "Formpresse", false),
        new(197, "R.O.N.I", "R.O.N.I", false),
        new(198, "Research lab", "Forschungslabor", false),
        new(199, "Three-way splitter", "3-Wege-Verteiler", false),
        new(200, "Three-way merger", "3-Wege-Zusammenführer", false),
        new(201, "Dynamic junction", "Dynamischer Bandknoten", false),
        new(202, "Storage silo", "Lagersilo", false),
        new(211, "Garage bay", "Garagen-Stellplatz", false),
        new(212, "Dust collector Mk 1", "Staubsammler Mk 1", false),
        new(213, "Dust collector Mk 2", "Staubsammler Mk 2", false),
        new(214, "Power pole", "Strommast", false),
        new(215, "Battery station", "Batteriestation", false),
        new(216, "Fusion forge", "Fusionsschmiede", false),
        new(217, "Drawable flag", "Bemalbare Flagge", false),
        new(218, "Infinite supply box", "Unerschöpfliche Vorratskiste", false),
    ];

    /// <summary>Robots with a home that can be switched off: robot vacuums, J.O.O.N.A.S. and R.O.N.I.</summary>
    public static bool IsRobot(int kind) => kind is 91 or 92 or 99 or 197;

    public static ObjectKind? FindObjectKind(int id) => ObjectKinds.FirstOrDefault(k => k.Id == id);

    /// <summary>Highest level of upgrade <paramref name="index"/> on a vehicle of type <paramref name="kind"/>
    /// (0 = the vehicle does not have this upgrade).</summary>
    public static int VehicleUpgradeMax(int kind, int index)
    {
        if (index >= VehicleUpgrades.Count) return 0;
        var up = VehicleUpgrades[index];
        return FindVehicleKind(kind) is { } v && (!v.HasUpgrades || up.NeedsHopper && !v.HasHopper) ? 0 : up.Max;
    }

    public static string ToolName(string id) => Tools.FirstOrDefault(t => t.Id == id)?.Name ?? id;

    public static string NodeName(string id) => Nodes.FirstOrDefault(n => n.Id == id)?.Name ?? id;

    /// <summary>The game's highest level of a node; mods may add nodes of their own (no limit known).</summary>
    public static int NodeMax(string id) => Nodes.FirstOrDefault(n => n.Id == id)?.Max ?? 10;

    public static bool IsGameTool(string id) => Tools.Any(t => t.Id == id);
    public static bool IsGameNode(string id) => Nodes.Any(n => n.Id == id);

    /// <summary>Silo size of a dust collector (where vehicles are unloaded) by structure kind; 0 for other kinds.</summary>
    public static double CollectorSiloCapacity(int kind) => kind switch { 212 => 6000, 213 => 12000, _ => 0 };

    /// <summary>Loc key of the storage type behind a canister key such as "robot/12".</summary>
    public static string CanisterKindKey(string key) => key.Split('/')[0] switch
    {
        "garagesilo" => "KindSilo",
        "garage" => "KindGarage",
        "robotdock" => "KindDock",
        "robot" => "KindRobot",
        "catcher" => "KindCatcher",
        var other => other,
    };
}
