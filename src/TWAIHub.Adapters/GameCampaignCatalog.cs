using TWAIHub.Contracts;

namespace TWAIHub.Adapters;

public sealed record GameCampaignOption(
    GameId Game,
    string Id,
    string DisplayNameEs,
    string DisplayNameEn,
    bool IsDlc,
    string? EraLabel = null)
{
    public string GetDisplayName(ContentLanguage language)
    {
        var baseName = language == ContentLanguage.En ? DisplayNameEn : DisplayNameEs;
        if (!IsDlc)
        {
            return baseName;
        }

        return baseName.StartsWith("DLC:", StringComparison.OrdinalIgnoreCase)
            ? baseName
            : $"DLC: {baseName}";
    }
}

// Curated per-game DLC/campaign catalog with historically/canonically matched factions, leader personas, and default strategies.
internal static class GameCampaignCatalog
{
    public static readonly IReadOnlyDictionary<GameId, GameCampaignOption[]> CampaignsByGame =
        new Dictionary<GameId, GameCampaignOption[]>
        {
            [GameId.Warhammer3] =
            [
                new(GameId.Warhammer3, "wh3_immortal_empires", "Imperios Inmortales (Combinada)", "Immortal Empires (Combined)", false),
                new(GameId.Warhammer3, "wh3_realm_of_chaos", "Reino del Caos (Base)", "Realm of Chaos (Base)", false),
                new(GameId.Warhammer3, "wh3_dlc_champions_of_chaos", "Campeones del Caos", "Champions of Chaos", true),
                new(GameId.Warhammer3, "wh3_dlc_forge_of_chaos_dwarfs", "Forja de los Enanos del Caos", "Forge of the Chaos Dwarfs", true),
                new(GameId.Warhammer3, "wh3_dlc_shadows_of_change", "Sombras del Cambio", "Shadows of Change", true),
                new(GameId.Warhammer3, "wh3_dlc_thrones_of_decay", "Tronos de la Decadencia", "Thrones of Decay", true),
                new(GameId.Warhammer3, "wh3_dlc_omens_of_destruction", "Presagios de Destrucción", "Omens of Destruction", true)
            ],
            [GameId.Rome2] =
            [
                new(GameId.Rome2, "main_rome", "Gran Campaña (Base + DLC facciones)", "Grand Campaign (Base + Faction DLCs)", false, "272 a. C."),
                new(GameId.Rome2, "emp_augustus", "Imperator Augustus", "Imperator Augustus", true, "41 a. C."),
                new(GameId.Rome2, "3c_empire_divided", "Imperio Dividido", "Empire Divided", true, "270 d. C."),
                new(GameId.Rome2, "pun_hannibal", "Aníbal a las Puertas", "Hannibal at the Gates", true, "218 a. C."),
                new(GameId.Rome2, "gaul_caesar", "César en las Galias", "Caesar in Gaul", true, "58 a. C."),
                new(GameId.Rome2, "pel_sparta", "Cólera de Esparta", "Wrath of Sparta", true, "432 a. C."),
                new(GameId.Rome2, "ita_rise_of_republic", "El Alzamiento de la República", "Rise of the Republic", true, "399 a. C.")
            ],
            [GameId.Shogun2] =
            [
                new(GameId.Shogun2, "sho_sengoku", "Sengoku Jidai (Base + DLC clanes)", "Sengoku Jidai (Base + Clan DLCs)", false, "1545"),
                new(GameId.Shogun2, "sho_rise_of_samurai", "El Alzamiento de los Samuráis", "Rise of the Samurai", true, "1175"),
                new(GameId.Shogun2, "sho_fall_of_samurai", "La Caída de los Samuráis", "Fall of the Samurai", true, "1864")
            ],
            [GameId.Attila] =
            [
                new(GameId.Attila, "att_grand_campaign", "Gran Campaña (Base + DLC culturas)", "Grand Campaign (Base + Culture DLCs)", false, "395 d. C."),
                new(GameId.Attila, "att_last_roman", "El Último Romano", "The Last Roman", true, "533 d. C."),
                new(GameId.Attila, "att_age_of_charlemagne", "La Era de Carlomagno", "Age of Charlemagne", true, "768 d. C.")
            ],
            [GameId.ThreeKingdoms] =
            [
                new(GameId.ThreeKingdoms, "3k_rise_of_warlords", "Alzamiento de los Señores (Base)", "Rise of the Warlords (Base)", false, "190 d. C."),
                new(GameId.ThreeKingdoms, "3k_dlc_yellow_turban", "Rebelión de los Turbantes Amarillos", "Yellow Turban Rebellion", true, "190 d. C."),
                new(GameId.ThreeKingdoms, "3k_dlc_eight_princes", "Ocho Príncipes", "Eight Princes", true, "291 d. C."),
                new(GameId.ThreeKingdoms, "3k_dlc_mandate_of_heaven", "Mandato del Cielo", "Mandate of Heaven", true, "182 d. C."),
                new(GameId.ThreeKingdoms, "3k_dlc_a_world_betrayed", "Un Mundo Traicionado", "A World Betrayed", true, "194 d. C."),
                new(GameId.ThreeKingdoms, "3k_dlc_furious_wild", "La Naturaleza Furiosa (Nanman)", "The Furious Wild (Nanman)", true, "190 d. C."),
                new(GameId.ThreeKingdoms, "3k_dlc_fates_divided", "Destinos Divididos", "Fates Divided", true, "200 d. C.")
            ],
            [GameId.TroyPharaoh] =
            [
                new(GameId.TroyPharaoh, "pharaoh_base", "Total War: Pharaoh + Dynasties", "Total War: Pharaoh + Dynasties", false, "1205 a. C."),
                new(GameId.TroyPharaoh, "troy_mythos", "Total War: Troy (+ DLCs)", "Total War: Troy (+ DLCs)", true, "1250 a. C.")
            ]
        };

    public static readonly IReadOnlyDictionary<string, GameFactionOption[]> FactionsByCampaign =
        new Dictionary<string, GameFactionOption[]>(StringComparer.OrdinalIgnoreCase)
        {
            // === WARHAMMER III ===
            ["wh3_immortal_empires"] =
            [
                F("wh_main_emp_empire", "El Imperio (Karl Franz)", "The Empire (Karl Franz)", "wh3_immortal_empires", "wh3_karl_franz", "pragmatic_diplomat"),
                F("wh2_dlc13_emp_golden_order", "Orden Dorada (Balthasar Gelt)", "Golden Order (Balthasar Gelt)", "wh3_immortal_empires", "wh3_balthasar_gelt", "mercantile_hegemon"),
                F("wh_main_dwf_dwarfs", "Enanos (Thorgrim)", "Dwarfs (Thorgrim)", "wh3_immortal_empires", "wh3_karaz_a_karak", "cautious_guardian"),
                F("wh3_main_cth_the_northern_provinces", "Gran Catai (Miao Ying)", "Grand Cathay (Miao Ying)", "wh3_immortal_empires", "wh3_miao_ying", "cautious_guardian"),
                F("wh3_main_cth_the_western_provinces", "Gran Catai (Zhao Ming)", "Grand Cathay (Zhao Ming)", "wh3_immortal_empires", "wh3_zhao_ming", "mercantile_hegemon"),
                F("wh3_main_ksl_the_ice_court", "Kislev (Katarin)", "Kislev (Katarin)", "wh3_immortal_empires", "wh3_katarin", "cautious_guardian"),
                F("wh3_main_ksl_the_great_orthodoxy", "Kislev (Kostaltyn)", "Kislev (Kostaltyn)", "wh3_immortal_empires", "wh3_kostaltyn", "proud_expansionist"),
                F("wh_main_brt_bretonnia", "Bretonia (Louen Leoncoeur)", "Bretonnia (Louen Leoncoeur)", "wh3_immortal_empires", "wh3_louen", "pragmatic_diplomat"),
                F("wh2_main_hef_eataine", "Altos Elfos (Tyrion)", "High Elves (Tyrion)", "wh3_immortal_empires", "wh3_tyrion", "pragmatic_diplomat"),
                F("wh2_main_def_naggarond", "Elfos Oscuros (Malekith)", "Dark Elves (Malekith)", "wh3_immortal_empires", "wh3_malekith", "proud_expansionist"),
                F("wh_main_grn_greenskins", "Pieles verdes (Grimgor)", "Greenskins (Grimgor)", "wh3_immortal_empires", "wh3_grimgor", "proud_expansionist"),
                F("wh_main_vmp_vampire_counts", "Condes Vampiro (Vlad)", "Vampire Counts (Vlad)", "wh3_immortal_empires", "wh3_vlad", "pragmatic_diplomat"),
                F("wh2_dlc09_tmb_khemri", "Reyes Funerarios (Settra)", "Tomb Kings (Settra)", "wh3_immortal_empires", "wh3_settra", "proud_expansionist"),
                F("wh2_main_lzd_hexoatl", "Hombres Lagarto (Mazdamundi)", "Lizardmen (Mazdamundi)", "wh3_immortal_empires", "wh3_mazdamundi", "cautious_guardian"),
                F("wh2_main_skv_clan_skyre", "Skaven (Ikit Claw)", "Skaven (Ikit Claw)", "wh3_immortal_empires", "wh3_ikit_claw", "mercantile_hegemon"),
                F("wh3_main_kho_exiles_of_khorne", "Khorne (Skarbrand)", "Khorne (Skarbrand)", "wh3_immortal_empires", "wh3_skarbrand", "proud_expansionist"),
                F("wh3_main_tze_oracles_of_tzeentch", "Tzeentch (Kairos)", "Tzeentch (Kairos)", "wh3_immortal_empires", "wh3_kairos", "pragmatic_diplomat"),
                F("wh3_main_nur_poxmakers_of_nurgle", "Nurgle (Ku'gath)", "Nurgle (Ku'gath)", "wh3_immortal_empires", "wh3_kugath", "cautious_guardian"),
                F("wh3_main_sla_seducers_of_slaanesh", "Slaanesh (N'Kari)", "Slaanesh (N'Kari)", "wh3_immortal_empires", "wh3_nkari", "mercantile_hegemon"),
                F("wh3_main_ogr_goldtooth", "Reinos Ogros (Greasus)", "Ogre Kingdoms (Greasus)", "wh3_immortal_empires", "wh3_greasus", "mercantile_hegemon"),
                F("wh_main_chs_chaos", "Guerreros del Caos (Archaon)", "Warriors of Chaos (Archaon)", "wh3_immortal_empires", "wh3_archaon", "proud_expansionist")
            ],
            ["wh3_realm_of_chaos"] =
            [
                F("wh3_main_ksl_the_ice_court", "Kislev (Katarin)", "Kislev (Katarin)", "wh3_realm_of_chaos", "wh3_katarin", "cautious_guardian"),
                F("wh3_main_ksl_the_great_orthodoxy", "Kislev (Kostaltyn)", "Kislev (Kostaltyn)", "wh3_realm_of_chaos", "wh3_kostaltyn", "proud_expansionist"),
                F("wh3_main_cth_the_northern_provinces", "Gran Catai (Miao Ying)", "Grand Cathay (Miao Ying)", "wh3_realm_of_chaos", "wh3_miao_ying", "cautious_guardian"),
                F("wh3_main_cth_the_western_provinces", "Gran Catai (Zhao Ming)", "Grand Cathay (Zhao Ming)", "wh3_realm_of_chaos", "wh3_zhao_ming", "mercantile_hegemon"),
                F("wh3_main_kho_exiles_of_khorne", "Exiliados de Khorne (Skarbrand)", "Exiles of Khorne (Skarbrand)", "wh3_realm_of_chaos", "wh3_skarbrand", "proud_expansionist"),
                F("wh3_main_tze_oracles_of_tzeentch", "Oráculos de Tzeentch (Kairos)", "Oracles of Tzeentch (Kairos)", "wh3_realm_of_chaos", "wh3_kairos", "pragmatic_diplomat"),
                F("wh3_main_nur_poxmakers_of_nurgle", "Poxmakers de Nurgle (Ku'gath)", "Poxmakers of Nurgle (Ku'gath)", "wh3_realm_of_chaos", "wh3_kugath", "cautious_guardian"),
                F("wh3_main_sla_seducers_of_slaanesh", "Seductores de Slaanesh (N'Kari)", "Seducers of Slaanesh (N'Kari)", "wh3_realm_of_chaos", "wh3_nkari", "mercantile_hegemon"),
                F("wh3_main_ogr_goldtooth", "Reinos Ogros (Greasus)", "Ogre Kingdoms (Greasus)", "wh3_realm_of_chaos", "wh3_greasus", "mercantile_hegemon")
            ],
            ["wh3_dlc_champions_of_chaos"] =
            [
                F("wh3_dlc20_chs_valkia", "Valkia la Sanguinaria (Khorne)", "Valkia the Bloody (Khorne)", "wh3_dlc_champions_of_chaos", "wh3_skarbrand", "proud_expansionist"),
                F("wh3_dlc20_chs_vilitch", "Vilitch el Maldito (Tzeentch)", "Vilitch the Curseling (Tzeentch)", "wh3_dlc_champions_of_chaos", "wh3_kairos", "pragmatic_diplomat"),
                F("wh3_dlc20_chs_festus", "Festus el Señor de las Sanguijuelas (Nurgle)", "Festus the Leechlord (Nurgle)", "wh3_dlc_champions_of_chaos", "wh3_kugath", "cautious_guardian"),
                F("wh3_dlc20_chs_azazel", "Azazel (Slaanesh)", "Azazel (Slaanesh)", "wh3_dlc_champions_of_chaos", "wh3_nkari", "mercantile_hegemon")
            ],
            ["wh3_dlc_forge_of_chaos_dwarfs"] =
            [
                F("wh3_dlc23_chd_astragoth", "Astragoth Mano de Hierro", "Astragoth Ironhand", "wh3_dlc_forge_of_chaos_dwarfs", "wh3_astragoth", "mercantile_hegemon"),
                F("wh3_dlc23_chd_legion_of_azgorh", "Drazhoath el Ceniza", "Drazhoath the Ashen", "wh3_dlc_forge_of_chaos_dwarfs", "wh3_astragoth", "proud_expansionist"),
                F("wh3_dlc23_chd_zhatan", "Zhatan el Negro", "Zhatan the Black", "wh3_dlc_forge_of_chaos_dwarfs", "wh3_astragoth", "proud_expansionist")
            ],
            ["wh3_dlc_shadows_of_change"] =
            [
                F("wh3_dlc24_cth_the_celestial_court", "Yuan Bo (Corte Celestial)", "Yuan Bo (The Celestial Court)", "wh3_dlc_shadows_of_change", "wh3_yuan_bo", "pragmatic_diplomat"),
                F("wh3_dlc24_ksl_daughters_of_the_forest", "Madre Ostankya (Hijas del Bosque)", "Mother Ostankya (Daughters of the Forest)", "wh3_dlc_shadows_of_change", "wh3_ostankya", "cautious_guardian"),
                F("wh3_dlc24_tze_the_deceivers", "El Cambiaformas (Los Embaucadores)", "The Changeling (The Deceivers)", "wh3_dlc_shadows_of_change", "wh3_kairos", "pragmatic_diplomat")
            ],
            ["wh3_dlc_thrones_of_decay"] =
            [
                F("wh3_dlc25_emp_wissenland", "Elspeth von Draken (Wissenland)", "Elspeth von Draken (Wissenland)", "wh3_dlc_thrones_of_decay", "wh3_elspeth_von_draken", "cautious_guardian"),
                F("wh3_dlc25_dwf_malakai", "Malakai Makaisson (Enanos)", "Malakai Makaisson (Dwarfs)", "wh3_dlc_thrones_of_decay", "wh3_malakai_makaisson", "proud_expansionist"),
                F("wh3_dlc25_nur_tamurkhan", "Tamurkhan (Nurgle)", "Tamurkhan (Nurgle)", "wh3_dlc_thrones_of_decay", "wh3_tamurkhan", "proud_expansionist")
            ],
            ["wh3_dlc_omens_of_destruction"] =
            [
                F("wh3_dlc26_kho_skulltaker", "Skulltaker (Khorne)", "Skulltaker (Khorne)", "wh3_dlc_omens_of_destruction", "wh3_skarbrand", "proud_expansionist"),
                F("wh3_dlc26_grn_gorbad_ironclaw", "Gorbad Garracierro (Pieles verdes)", "Gorbad Ironclaw (Greenskins)", "wh3_dlc_omens_of_destruction", "wh3_grimgor", "proud_expansionist"),
                F("wh3_dlc26_ogr_golgfag", "Golgfag Comehombres (Ogros)", "Golgfag Maneater (Ogres)", "wh3_dlc_omens_of_destruction", "wh3_greasus", "mercantile_hegemon")
            ],

            // === ROME II (78/78 verified playable factions across all 7 official campaigns + DLCs) ===
            ["main_rome"] =
            [
                F("rom_rome", "Roma", "Rome", "main_rome", "rome2_senate", "pragmatic_diplomat"),
                F("rom_carthage", "Cartago", "Carthage", "main_rome", "r2_hannibal_carthage", "mercantile_hegemon"),
                F("rom_macedon", "Macedonia", "Macedon", "main_rome", "r2_macedon_antigonids", "proud_expansionist"),
                F("rom_ptolemaics", "Egipto (Dinastía Ptolemaica)", "Egypt (Ptolemaic Dynasty)", "main_rome", "r2_egypt_ptolemy", "mercantile_hegemon"),
                F("rom_seleucid", "Imperio seléucida", "Seleucid Empire", "main_rome", "r2_seleucid_antiochus", "pragmatic_diplomat"),
                F("rom_parthia", "Partia", "Parthia", "main_rome", "r2_parthia_arsaces", "mercantile_hegemon"),
                F("rom_arverni", "Arvernos", "Arverni", "main_rome", "r2_arverni_vercingetorix", "cautious_guardian"),
                F("rom_iceni", "Icenos", "Iceni", "main_rome", "r2_iceni_boudica", "cautious_guardian"),
                F("rom_suebi", "Suevos", "Suebi", "main_rome", "r2_suebi_ariovistus", "proud_expansionist"),
                F("rom_sparta", "Esparta (DLC Estados Griegos)", "Sparta (Greek States DLC)", "main_rome", "r2_sparta_cleomenes", "cautious_guardian"),
                F("rom_athens", "Atenas (DLC Estados Griegos)", "Athens (Greek States DLC)", "main_rome", "r2_athens_strategos", "mercantile_hegemon"),
                F("rom_epirus", "Epiro (DLC Estados Griegos)", "Epirus (Greek States DLC)", "main_rome", "r2_epirus_pyrrhus", "proud_expansionist"),
                F("rom_pontus", "Ponto", "Pontus", "main_rome", "r2_pontus_mithridates", "pragmatic_diplomat"),
                F("rom_baktria", "Bactria", "Baktria", "main_rome", "r2_baktria_euthydemus", "mercantile_hegemon"),
                F("rom_armenia", "Armenia", "Armenia", "main_rome", "r2_armenia_tigranes", "cautious_guardian"),
                F("rom_massilia", "Masalia", "Massilia", "main_rome", "r2_pergamon_attalus", "mercantile_hegemon"),
                F("rom_getae", "Getas (FLC)", "Getae (FLC)", "main_rome", "r2_balkan_burebista", "cautious_guardian"),
                F("rom_boii", "Boyos (DLC César en las Galias)", "Boii (Caesar in Gaul DLC)", "main_rome", "r2_celtic_brennus", "proud_expansionist"),
                F("rom_galatia", "Galacia (DLC César en las Galias)", "Galatia (Caesar in Gaul DLC)", "main_rome", "r2_celtic_brennus", "proud_expansionist"),
                F("rom_nervii", "Nervios (DLC César en las Galias)", "Nervii (Caesar in Gaul DLC)", "main_rome", "r2_celtic_brennus", "cautious_guardian"),
                F("rom_arevaci", "Arévacos (DLC Aníbal a las Puertas)", "Arevaci (Hannibal at the Gates DLC)", "main_rome", "r2_iberian_viriathus", "cautious_guardian"),
                F("rom_lusitani", "Lusitanos (DLC Aníbal a las Puertas)", "Lusitani (Hannibal at the Gates DLC)", "main_rome", "r2_iberian_viriathus", "proud_expansionist"),
                F("rom_syracuse", "Siracusa (DLC Aníbal a las Puertas)", "Syracuse (Hannibal at the Gates DLC)", "main_rome", "r2_syracuse_hiero", "mercantile_hegemon"),
                F("rom_ardiaei", "Ardieos (DLC Piratas y Saqueadores)", "Ardiaei (Pirates & Raiders DLC)", "main_rome", "r2_illyria_teuta", "proud_expansionist"),
                F("rom_odryssia", "Reino Odrisio (DLC Piratas y Saqueadores)", "Odrysian Kingdom (Pirates & Raiders DLC)", "main_rome", "r2_balkan_burebista", "proud_expansionist"),
                F("rom_tylis", "Tilis (DLC Piratas y Saqueadores)", "Tylis (Pirates & Raiders DLC)", "main_rome", "r2_balkan_burebista", "proud_expansionist"),
                F("rom_pergamon", "Pérgamo (DLC Mar Negro)", "Pergamon (Black Sea DLC)", "main_rome", "r2_pergamon_attalus", "mercantile_hegemon"),
                F("rom_cimmeria", "Cimerios (DLC Mar Negro)", "Cimmeria (Black Sea DLC)", "main_rome", "r2_pontus_mithridates", "pragmatic_diplomat"),
                F("rom_colchis", "Cólquida (DLC Mar Negro)", "Colchis (Black Sea DLC)", "main_rome", "r2_pontus_mithridates", "mercantile_hegemon"),
                F("rom_scythia", "Escitia Real (DLC Nómadas)", "Royal Scythia (Nomads DLC)", "main_rome", "r2_steppe_ateas", "proud_expansionist"),
                F("rom_roxolani", "Roxolanos (DLC Nómadas)", "Roxolani (Nomads DLC)", "main_rome", "r2_steppe_ateas", "proud_expansionist"),
                F("rom_massagetae", "Masagetas (DLC Nómadas)", "Massagetae (Nomads DLC)", "main_rome", "r2_steppe_ateas", "cautious_guardian"),
                F("rom_kush", "Kush (DLC Reinos del Desierto)", "Kush (Desert Kingdoms DLC)", "main_rome", "r2_kush_amanirenas", "cautious_guardian"),
                F("rom_saba", "Saba (DLC Reinos del Desierto)", "Saba (Desert Kingdoms DLC)", "main_rome", "r2_arabia_malichus", "mercantile_hegemon"),
                F("rom_nabatea", "Nabatea (DLC Reinos del Desierto)", "Nabatea (Desert Kingdoms DLC)", "main_rome", "r2_arabia_malichus", "mercantile_hegemon"),
                F("rom_masaesyli", "Masaesyli (DLC Reinos del Desierto)", "Masaesyli (Desert Kingdoms DLC)", "main_rome", "r2_numidia_syphax", "proud_expansionist")
            ],
            ["emp_augustus"] =
            [
                F("emp_octavian", "Roma de Octaviano", "Octavian's Rome", "emp_augustus", "r2_aug_octavian", "pragmatic_diplomat"),
                F("emp_antony", "Roma de Marco Antonio", "Antony's Rome", "emp_augustus", "r2_aug_antony", "proud_expansionist"),
                F("emp_lepidus", "Roma de Lépido", "Lepidus's Rome", "emp_augustus", "r2_aug_lepidus", "cautious_guardian"),
                F("emp_pompey", "Roma de Sexto Pompeyo", "Pompey's Rome", "emp_augustus", "r2_aug_pompey", "mercantile_hegemon"),
                F("emp_egypt", "Egipto (Cleopatra VII)", "Egypt (Cleopatra VII)", "emp_augustus", "r2_aug_cleopatra", "mercantile_hegemon"),
                F("emp_parthia", "Partia", "Parthia", "emp_augustus", "r2_parthia_arsaces", "mercantile_hegemon"),
                F("emp_armenia", "Armenia", "Armenia", "emp_augustus", "r2_armenia_tigranes", "cautious_guardian"),
                F("emp_dacia", "Dacia", "Dacia", "emp_augustus", "r2_balkan_burebista", "proud_expansionist"),
                F("emp_iceni", "Icenos", "Iceni", "emp_augustus", "r2_iceni_boudica", "cautious_guardian"),
                F("emp_marcomanni", "Marcomanos", "Marcomanni", "emp_augustus", "r2_gothic_cniva", "proud_expansionist")
            ],
            ["3c_empire_divided"] =
            [
                F("3c_rome", "Roma (Aureliano)", "Rome (Aurelian)", "3c_empire_divided", "r2_3c_aurelian", "proud_expansionist"),
                F("3c_gallicemp", "Imperio Galo (Tétrico I)", "Gallic Rome (Tetricus I)", "3c_empire_divided", "r2_3c_tetricus", "cautious_guardian"),
                F("3c_palmyra", "Palmira (Zenobia)", "Palmyra (Zenobia)", "3c_empire_divided", "r2_3c_zenobia", "mercantile_hegemon"),
                F("3c_sassanid", "Imperio Sasánida (Sapor I)", "Sassanid Empire (Shapur I)", "3c_empire_divided", "r2_3c_sassanid", "proud_expansionist"),
                F("3c_armenia", "Armenia", "Armenia", "3c_empire_divided", "r2_armenia_tigranes", "cautious_guardian"),
                F("3c_gothi", "Godos", "Goths", "3c_empire_divided", "r2_gothic_cniva", "proud_expansionist"),
                F("3c_marcomanni", "Marcomanos", "Marcomanni", "3c_empire_divided", "r2_gothic_cniva", "cautious_guardian"),
                F("3c_saxoni", "Sajones", "Saxons", "3c_empire_divided", "r2_gothic_cniva", "proud_expansionist"),
                F("3c_alani", "Alanos", "Alani", "3c_empire_divided", "r2_steppe_ateas", "proud_expansionist"),
                F("3c_caledoni", "Caledonia", "Caledoni", "3c_empire_divided", "r2_iceni_boudica", "cautious_guardian")
            ],
            ["pun_hannibal"] =
            [
                F("pun_carthage", "Cartago (Aníbal Barca)", "Carthage (Hannibal Barca)", "pun_hannibal", "r2_pun_hannibal", "proud_expansionist"),
                F("pun_rome", "Roma (Escipión)", "Rome (Scipio)", "pun_hannibal", "r2_pun_rome", "pragmatic_diplomat"),
                F("pun_syracuse", "Siracusa", "Syracuse", "pun_hannibal", "r2_syracuse_hiero", "mercantile_hegemon"),
                F("pun_arevaci", "Arévacos", "Arevaci", "pun_hannibal", "r2_iberian_viriathus", "cautious_guardian"),
                F("pun_lusitani", "Lusitanos", "Lusitani", "pun_hannibal", "r2_iberian_viriathus", "proud_expansionist")
            ],
            ["gaul_caesar"] =
            [
                F("gaul_rome", "Roma (Julio César)", "Rome (Julius Caesar)", "gaul_caesar", "r2_gaul_caesar", "proud_expansionist"),
                F("gaul_arverni", "Arvernos (Vercingétorix)", "Arverni (Vercingetorix)", "gaul_caesar", "r2_gaul_vercingetorix", "cautious_guardian"),
                F("gaul_nervii", "Nervios", "Nervii", "gaul_caesar", "r2_celtic_brennus", "cautious_guardian"),
                F("gaul_suebi", "Suevos (Ariovisto)", "Suebi (Ariovistus)", "gaul_caesar", "r2_suebi_ariovistus", "proud_expansionist")
            ],
            ["pel_sparta"] =
            [
                F("pel_sparta", "Esparta", "Sparta", "pel_sparta", "r2_sparta_cleomenes", "cautious_guardian"),
                F("pel_athenai", "Atenas", "Athens", "pel_sparta", "r2_athens_strategos", "mercantile_hegemon"),
                F("pel_korinthos", "Corinto", "Corinth", "pel_sparta", "r2_corinth_boeotia", "mercantile_hegemon"),
                F("pel_boiotia", "Liga Beocia", "Boeotian League", "pel_sparta", "r2_corinth_boeotia", "pragmatic_diplomat")
            ],
            ["ita_rise_of_republic"] =
            [
                F("inv_rome", "Roma (Camilo)", "Rome (Camillus)", "ita_rise_of_republic", "r2_ita_camillus", "cautious_guardian"),
                F("inv_taranto", "Tarento", "Taras", "ita_rise_of_republic", "r2_italy_pontius", "mercantile_hegemon"),
                F("inv_syracuse", "Siracusa", "Syracuse", "ita_rise_of_republic", "r2_syracuse_hiero", "proud_expansionist"),
                F("inv_samnites", "Samnitas", "Samnites", "ita_rise_of_republic", "r2_italy_pontius", "proud_expansionist"),
                F("inv_tarchuna", "Tarquinia (Etruscos)", "Tarchuna (Etruscans)", "ita_rise_of_republic", "r2_italy_pontius", "mercantile_hegemon"),
                F("inv_veneti", "Vénetos", "Veneti", "ita_rise_of_republic", "r2_italy_pontius", "pragmatic_diplomat"),
                F("inv_senones", "Senones (Galos)", "Senones (Gauls)", "ita_rise_of_republic", "r2_celtic_brennus", "proud_expansionist"),
                F("inv_insubres", "Insubres", "Insubres", "ita_rise_of_republic", "r2_celtic_brennus", "cautious_guardian"),
                F("inv_iolei", "Iolei (Cerdeña)", "Iolei (Sardinia)", "ita_rise_of_republic", "r2_italy_pontius", "cautious_guardian")
            ],

            // === SHOGUN 2 ===
            ["sho_sengoku"] =
            [
                F("sho_oda", "Clan Oda (Nobunaga)", "Oda Clan (Nobunaga)", "sho_sengoku", "s2_oda_nobunaga", "proud_expansionist"),
                F("sho_takeda", "Clan Takeda (Shingen)", "Takeda Clan (Shingen)", "sho_sengoku", "s2_takeda_shingen", "proud_expansionist"),
                F("sho_uesugi", "Clan Uesugi (Kenshin)", "Uesugi Clan (Kenshin)", "sho_sengoku", "s2_uesugi_kenshin", "cautious_guardian"),
                F("sho_tokugawa", "Clan Tokugawa (Ieyasu)", "Tokugawa Clan (Ieyasu)", "sho_sengoku", "s2_tokugawa_ieyasu", "pragmatic_diplomat"),
                F("sho_date", "Clan Date (Masamune)", "Date Clan (Masamune)", "sho_sengoku", "s2_date_masamune", "mercantile_hegemon"),
                F("sho_shimazu", "Clan Shimazu", "Shimazu Clan", "sho_sengoku", "s2_shimazu_takahisa", "mercantile_hegemon"),
                F("sho_chosokabe", "Clan Chosokabe", "Chosokabe Clan", "sho_sengoku", "s2_chosokabe_motochika", "cautious_guardian"),
                F("sho_mori", "Clan Mori", "Mori Clan", "sho_sengoku", "s2_mori_motonari", "pragmatic_diplomat"),
                F("sho_hojo", "Clan Hojo", "Hojo Clan", "sho_sengoku", "shogun2_daimyo", "cautious_guardian"),
                F("sho_hattori", "Clan Hattori (DLC)", "Hattori Clan (DLC)", "sho_sengoku", "shogun2_daimyo", "pragmatic_diplomat"),
                F("sho_ikko_ikki", "Ikko Ikki (DLC)", "Ikko Ikki (DLC)", "sho_sengoku", "s2_uesugi_kenshin", "proud_expansionist"),
                F("sho_otomo", "Clan Otomo (DLC)", "Otomo Clan (DLC)", "sho_sengoku", "s2_shimazu_takahisa", "mercantile_hegemon")
            ],
            ["sho_rise_of_samurai"] =
            [
                F("sho_rots_fukuhara_taira", "Fukuhara Taira", "Fukuhara Taira", "sho_rise_of_samurai", "s2_rots_taira", "mercantile_hegemon"),
                F("sho_rots_yashima_taira", "Yashima Taira", "Yashima Taira", "sho_rise_of_samurai", "s2_rots_taira", "proud_expansionist"),
                F("sho_rots_kamakura_minamoto", "Kamakura Minamoto", "Kamakura Minamoto", "sho_rise_of_samurai", "shogun2_daimyo", "proud_expansionist"),
                F("sho_rots_kiso_minamoto", "Kiso Minamoto", "Kiso Minamoto", "sho_rise_of_samurai", "shogun2_daimyo", "cautious_guardian"),
                F("sho_rots_hiraizumi_fujiwara", "Hiraizumi Fujiwara", "Hiraizumi Fujiwara", "sho_rise_of_samurai", "shogun2_daimyo", "pragmatic_diplomat"),
                F("sho_rots_kubota_fujiwara", "Kubota Fujiwara", "Kubota Fujiwara", "sho_rise_of_samurai", "shogun2_daimyo", "mercantile_hegemon")
            ],
            ["sho_fall_of_samurai"] =
            [
                F("sho_fots_satsuma", "Satsuma (Imperial)", "Satsuma (Imperial)", "sho_fall_of_samurai", "s2_fots_satsuma", "pragmatic_diplomat"),
                F("sho_fots_choshu", "Choshu (Imperial)", "Choshu (Imperial)", "sho_fall_of_samurai", "s2_fots_satsuma", "proud_expansionist"),
                F("sho_fots_tosa", "Tosa (Imperial)", "Tosa (Imperial)", "sho_fall_of_samurai", "s2_fots_satsuma", "mercantile_hegemon"),
                F("sho_fots_aizu", "Aizu (Shogunato)", "Aizu (Shogunate)", "sho_fall_of_samurai", "s2_fots_aizu", "cautious_guardian"),
                F("sho_fots_nagaoka", "Nagaoka (Shogunato)", "Nagaoka (Shogunate)", "sho_fall_of_samurai", "s2_fots_aizu", "pragmatic_diplomat"),
                F("sho_fots_jozai", "Jozai (Shogunato)", "Jozai (Shogunate)", "sho_fall_of_samurai", "s2_fots_aizu", "proud_expansionist"),
                F("sho_fots_sendai", "Sendai (Shogunato)", "Sendai (Shogunate)", "sho_fall_of_samurai", "s2_fots_aizu", "cautious_guardian"),
                F("sho_fots_saga", "Saga (Imperial)", "Saga (Imperial)", "sho_fall_of_samurai", "s2_fots_satsuma", "mercantile_hegemon")
            ],

            // === ATTILA ===
            ["att_grand_campaign"] =
            [
                F("att_fact_western_roman_empire", "Imperio romano de Occidente", "Western Roman Empire", "att_grand_campaign", "att_wre_honorius", "cautious_guardian"),
                F("att_fact_eastern_roman_empire", "Imperio romano de Oriente", "Eastern Roman Empire", "att_grand_campaign", "att_ere_arcadius", "mercantile_hegemon"),
                F("att_fact_sassanid_empire", "Imperio sasánida", "Sassanid Empire", "att_grand_campaign", "att_sassanid_yazdegerd", "pragmatic_diplomat"),
                F("att_fact_huns", "Hunos (Atila)", "Huns (Attila)", "att_grand_campaign", "att_huns_attila", "proud_expansionist"),
                F("att_fact_visigoths", "Visigodos (Alarico)", "Visigoths (Alaric)", "att_grand_campaign", "att_visigoths_alaric", "pragmatic_diplomat"),
                F("att_fact_ostrogoths", "Ostrogodos", "Ostrogoths", "att_grand_campaign", "att_visigoths_alaric", "pragmatic_diplomat"),
                F("att_fact_franks", "Francos", "Franks", "att_grand_campaign", "att_charlemagne", "proud_expansionist"),
                F("att_fact_saxons", "Sajones", "Saxons", "att_grand_campaign", "att_charlemagne", "proud_expansionist"),
                F("att_fact_vandals", "Vándalos", "Vandals", "att_grand_campaign", "att_visigoths_alaric", "mercantile_hegemon"),
                F("att_fact_langobards", "Lombardos (DLC)", "Langobards (DLC)", "att_grand_campaign", "att_visigoths_alaric", "proud_expansionist"),
                F("att_fact_himyar", "Himyar (DLC Imperios de Arena)", "Himyar (Empires of Sand DLC)", "att_grand_campaign", "att_ere_arcadius", "mercantile_hegemon"),
                F("att_fact_aksum", "Aksum (DLC Imperios de Arena)", "Aksum (Empires of Sand DLC)", "att_grand_campaign", "att_ere_arcadius", "mercantile_hegemon"),
                F("att_fact_picts", "Pictos (DLC Celtas)", "Picts (Celts DLC)", "att_grand_campaign", "att_wre_honorius", "cautious_guardian"),
                F("att_fact_anteans", "Antes (DLC Eslavos)", "Anteans (Slavic DLC)", "att_grand_campaign", "att_wre_honorius", "cautious_guardian"),
                F("att_fact_danes", "Danos (DLC Vikingos)", "Danes (Vikings DLC)", "att_grand_campaign", "att_charlemagne", "mercantile_hegemon")
            ],
            ["att_last_roman"] =
            [
                F("att_lr_roman_expedition", "Expedición Romana (Belisario)", "Roman Expedition (Belisarius)", "att_last_roman", "att_belisarius", "pragmatic_diplomat"),
                F("att_lr_vandals", "Reino Vándalo", "Vandalic Kingdom", "att_last_roman", "att_visigoths_alaric", "cautious_guardian"),
                F("att_lr_ostrogoths", "Reino Ostrogodo", "Ostrogothic Kingdom", "att_last_roman", "att_visigoths_alaric", "pragmatic_diplomat"),
                F("att_lr_visigoths", "Reino Visigodo", "Visigothic Kingdom", "att_last_roman", "att_visigoths_alaric", "cautious_guardian"),
                F("att_lr_franks", "Reino Franco", "Frankish Kingdom", "att_last_roman", "att_charlemagne", "proud_expansionist")
            ],
            ["att_age_of_charlemagne"] =
            [
                F("att_aoc_charlemagne", "Reino de Carlomagno", "Kingdom of Charlemagne", "att_age_of_charlemagne", "att_charlemagne", "proud_expansionist"),
                F("att_aoc_cordoba", "Emirato de Córdoba", "Emirate of Cordoba", "att_age_of_charlemagne", "att_cordoba_abd", "mercantile_hegemon"),
                F("att_aoc_asturias", "Reino de Asturias", "Kingdom of Asturias", "att_age_of_charlemagne", "att_asturias_aurelius", "cautious_guardian"),
                F("att_aoc_mercia", "Reino de Mercia", "Kingdom of Mercia", "att_age_of_charlemagne", "att_charlemagne", "pragmatic_diplomat"),
                F("att_aoc_lombards", "Reino de los Lombardos", "Kingdom of the Lombards", "att_age_of_charlemagne", "att_charlemagne", "cautious_guardian"),
                F("att_aoc_avars", "Jaganato Ávaro", "Avar Khaganate", "att_age_of_charlemagne", "att_huns_attila", "proud_expansionist"),
                F("att_aoc_danes", "Danos", "Danes", "att_age_of_charlemagne", "att_charlemagne", "mercantile_hegemon")
            ],

            // === THREE KINGDOMS ===
            ["3k_rise_of_warlords"] =
            [
                F("3k_main_faction_cao_cao", "Cao Cao", "Cao Cao", "3k_rise_of_warlords", "3k_cao_cao", "pragmatic_diplomat"),
                F("3k_main_faction_liu_bei", "Liu Bei", "Liu Bei", "3k_rise_of_warlords", "3k_liu_bei", "cautious_guardian"),
                F("3k_main_faction_sun_jian", "Sun Jian", "Sun Jian", "3k_rise_of_warlords", "3k_sun_jian", "proud_expansionist"),
                F("3k_main_faction_yuan_shao", "Yuan Shao", "Yuan Shao", "3k_rise_of_warlords", "3k_yuan_shao", "pragmatic_diplomat"),
                F("3k_main_faction_dong_zhuo", "Dong Zhuo", "Dong Zhuo", "3k_rise_of_warlords", "3k_dong_zhuo", "proud_expansionist"),
                F("3k_main_faction_kong_rong", "Kong Rong", "Kong Rong", "3k_rise_of_warlords", "3k_kong_rong", "mercantile_hegemon"),
                F("3k_main_faction_yuan_shu", "Yuan Shu", "Yuan Shu", "3k_rise_of_warlords", "3k_yuan_shao", "mercantile_hegemon"),
                F("3k_main_faction_liu_biao", "Liu Biao", "Liu Biao", "3k_rise_of_warlords", "3k_liu_bei", "cautious_guardian"),
                F("3k_main_faction_ma_teng", "Ma Teng", "Ma Teng", "3k_rise_of_warlords", "3k_sun_jian", "proud_expansionist"),
                F("3k_main_faction_gongsun_zan", "Gongsun Zan", "Gongsun Zan", "3k_rise_of_warlords", "3k_sun_jian", "proud_expansionist")
            ],
            ["3k_dlc_yellow_turban"] =
            [
                F("3k_dlc02_faction_he_yi", "He Yi", "He Yi", "3k_dlc_yellow_turban", "3k_zhang_jue", "cautious_guardian"),
                F("3k_dlc02_faction_gong_du", "Gong Du", "Gong Du", "3k_dlc_yellow_turban", "3k_zhang_jue", "proud_expansionist"),
                F("3k_dlc02_faction_huang_shao", "Huang Shao", "Huang Shao", "3k_dlc_yellow_turban", "3k_zhang_jue", "pragmatic_diplomat")
            ],
            ["3k_dlc_eight_princes"] =
            [
                F("3k_dlc03_faction_sima_lun", "Sima Lun", "Sima Lun", "3k_dlc_eight_princes", "3k_cao_cao", "pragmatic_diplomat"),
                F("3k_dlc03_faction_sima_ying", "Sima Ying", "Sima Ying", "3k_dlc_eight_princes", "3k_liu_bei", "cautious_guardian"),
                F("3k_dlc03_faction_sima_yue", "Sima Yue", "Sima Yue", "3k_dlc_eight_princes", "3k_yuan_shao", "pragmatic_diplomat"),
                F("3k_dlc03_faction_sima_ai", "Sima Ai", "Sima Ai", "3k_dlc_eight_princes", "3k_liu_bei", "cautious_guardian")
            ],
            ["3k_dlc_mandate_of_heaven"] =
            [
                F("3k_dlc04_faction_zhang_jue", "Zhang Jue (Turbantes Amarillos)", "Zhang Jue (Yellow Turbans)", "3k_dlc_mandate_of_heaven", "3k_zhang_jue", "cautious_guardian"),
                F("3k_dlc04_faction_emperor_ling", "Emperador Ling (Dinastía Han)", "Emperor Ling (Han Empire)", "3k_dlc_mandate_of_heaven", "3k_yuan_shao", "cautious_guardian"),
                F("3k_dlc04_faction_liu_hong", "Liu Chong", "Liu Chong", "3k_dlc_mandate_of_heaven", "3k_liu_bei", "pragmatic_diplomat"),
                F("3k_dlc04_faction_cao_cao", "Cao Cao", "Cao Cao", "3k_dlc_mandate_of_heaven", "3k_cao_cao", "pragmatic_diplomat")
            ],
            ["3k_dlc_a_world_betrayed"] =
            [
                F("3k_dlc05_faction_lu_bu", "Lü Bu", "Lu Bu", "3k_dlc_a_world_betrayed", "3k_lu_bu", "proud_expansionist"),
                F("3k_dlc05_faction_sun_ce", "Sun Ce", "Sun Ce", "3k_dlc_a_world_betrayed", "3k_sun_ce", "proud_expansionist"),
                F("3k_main_faction_cao_cao", "Cao Cao", "Cao Cao", "3k_dlc_a_world_betrayed", "3k_cao_cao", "pragmatic_diplomat"),
                F("3k_main_faction_liu_bei", "Liu Bei", "Liu Bei", "3k_dlc_a_world_betrayed", "3k_liu_bei", "cautious_guardian")
            ],
            ["3k_dlc_furious_wild"] =
            [
                F("3k_dlc06_faction_meng_huo", "Meng Huo (Nanman)", "Meng Huo (Nanman)", "3k_dlc_furious_wild", "3k_meng_huo", "cautious_guardian"),
                F("3k_dlc06_faction_lady_zhurong", "Dama Zhurong (Nanman)", "Lady Zhurong (Nanman)", "3k_dlc_furious_wild", "3k_meng_huo", "proud_expansionist"),
                F("3k_dlc06_faction_king_mulu", "Rey Mulu (Nanman)", "King Mulu (Nanman)", "3k_dlc_furious_wild", "3k_meng_huo", "cautious_guardian"),
                F("3k_dlc06_faction_king_shamoke", "Rey Shamoke (Nanman)", "King Shamoke (Nanman)", "3k_dlc_furious_wild", "3k_meng_huo", "proud_expansionist")
            ],
            ["3k_dlc_fates_divided"] =
            [
                F("3k_main_faction_cao_cao", "Cao Cao", "Cao Cao", "3k_dlc_fates_divided", "3k_cao_cao", "pragmatic_diplomat"),
                F("3k_main_faction_yuan_shao", "Yuan Shao", "Yuan Shao", "3k_dlc_fates_divided", "3k_yuan_shao", "pragmatic_diplomat"),
                F("3k_dlc07_faction_liu_yan", "Liu Yan / Liu Zhang", "Liu Yan / Liu Zhang", "3k_dlc_fates_divided", "3k_liu_bei", "cautious_guardian")
            ],

            // === TROY / PHARAOH ===
            ["pharaoh_base"] =
            [
                F("pharaoh_ramesses", "Ramsés (Egipto)", "Ramesses (Egypt)", "pharaoh_base", "tp_ramesses", "proud_expansionist"),
                F("pharaoh_seti", "Seti (Alto Egipto)", "Seti (Upper Egypt)", "pharaoh_base", "tp_seti", "cautious_guardian"),
                F("pharaoh_tausret", "Tausret (Egipto)", "Tausret (Egypt)", "pharaoh_base", "tp_tausret", "pragmatic_diplomat"),
                F("pharaoh_suppiluliuma", "Suppiluliuma II (Hatti)", "Suppiluliuma II (Hatti)", "pharaoh_base", "tp_suppiluliuma", "cautious_guardian"),
                F("pharaoh_bay", "Bay (Canaán)", "Bay (Canaan)", "pharaoh_base", "tp_bay", "mercantile_hegemon"),
                F("pharaoh_amenmesse", "Amenmeses (Kush/Nubia)", "Amenmesse (Kush/Nubia)", "pharaoh_base", "tp_ramesses", "mercantile_hegemon"),
                F("pharaoh_irsu", "Irsu (Canaán)", "Irsu (Canaan)", "pharaoh_base", "tp_bay", "proud_expansionist"),
                F("pharaoh_kurunta", "Kurunta (Tarhuntassa)", "Kurunta (Tarhuntassa)", "pharaoh_base", "tp_suppiluliuma", "proud_expansionist"),
                F("pharaoh_dyn_babylon", "Babilonia (Dynasties)", "Babylon (Dynasties)", "pharaoh_base", "tp_suppiluliuma", "pragmatic_diplomat"),
                F("pharaoh_dyn_assyria", "Asiria (Dynasties)", "Assyria (Dynasties)", "pharaoh_base", "tp_seti", "proud_expansionist")
            ],
            ["troy_mythos"] =
            [
                F("troy_mycenae", "Micenas (Agamenón)", "Mycenae (Agamemnon)", "troy_mythos", "tp_agamemnon", "proud_expansionist"),
                F("troy_achilles", "Ftía (Aquiles)", "Phthia (Achilles)", "troy_mythos", "tp_achilles", "proud_expansionist"),
                F("troy_ithaca", "Ítaca (Odiseo)", "Ithaca (Odysseus)", "troy_mythos", "tp_odysseus", "mercantile_hegemon"),
                F("troy_sparta", "Esparta (Menelao)", "Sparta (Menelaus)", "troy_mythos", "tp_agamemnon", "cautious_guardian"),
                F("troy_hector", "Troya (Héctor)", "Troy (Hector)", "troy_mythos", "tp_hector", "cautious_guardian"),
                F("troy_paris", "Troya (Paris)", "Troy (Paris)", "troy_mythos", "tp_paris", "pragmatic_diplomat"),
                F("troy_dardanus", "Dardania (Eneas)", "Dardania (Aeneas)", "troy_mythos", "tp_hector", "pragmatic_diplomat"),
                F("troy_lycia", "Licia (Sarpedón)", "Lycia (Sarpedon)", "troy_mythos", "tp_odysseus", "mercantile_hegemon"),
                F("troy_amazon_hippolyta", "Amazonas (Hipólita, DLC)", "Amazons (Hippolyta, DLC)", "troy_mythos", "tp_hector", "cautious_guardian"),
                F("troy_amazon_penthesilea", "Amazonas (Pentesilea, DLC)", "Amazons (Penthesilea, DLC)", "troy_mythos", "tp_achilles", "proud_expansionist")
            ]
        };

    private static GameFactionOption F(
        string id,
        string es,
        string en,
        string campaignId,
        string defaultPersonaId,
        string defaultStrategyId) =>
        new(id, es, en, campaignId, DefaultPersonaId: defaultPersonaId, DefaultStrategyId: defaultStrategyId);
}
