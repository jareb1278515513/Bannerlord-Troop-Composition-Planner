using System;
using System.Collections.Generic;
using TaleWorlds.Localization;
using TroopCompositionPlanner.Core.Presentation;

namespace TroopCompositionPlanner.Game.UI
{
    internal static class PlannerText
    {
        // English fallbacks. Native translations follow the game; cached embedded catalogs allow an override.
        private static readonly Dictionary<string, string> Defaults = new Dictionary<string, string>
        {
            ["transfer_boundary"] = "This side is outside your composition. The target statistics below refer only to your party's current preview; transfers take effect when confirmed.",
            ["transfer_training_hint"] = "Can upgrade into a target. After joining your soldiers, shared routes are split by the reachable targets' positive ratios; all-zero ratios remain unassigned. Prisoners are not counted as soldiers.",
            ["transfer_unknown_hint"] = "Troop or upgrade data could not be verified. No training route is assumed.",
            ["mcm_general"] = "General",
            ["mcm_display"] = "Display",
            ["mcm_language"] = "Mod language",
            ["mcm_follow_game"] = "Follow game",
            ["mcm_language_hint"] = "Only changes this mod. Troop names and the MCM menu keep the game language. Save to apply.",
            ["mcm_soldiers"] = "Show soldier labels",
            ["mcm_soldiers_hint"] = "Show this mod's labels on soldiers. Hiding them does not change composition statistics.",
            ["mcm_prisoners"] = "Show prisoner labels",
            ["mcm_prisoners_hint"] = "Show target and trainable prisoner labels. Does not affect native recruitment.",
            ["mcm_excess"] = "Show yellow excess warning",
            ["mcm_excess_hint"] = "Show the separate yellow excess label when soldier labels are enabled. Keep the original target or training label.",
            ["mcm_hints"] = "Show detailed hover hints",
            ["mcm_hints_hint"] = "Control detailed hints for troop labels and preset rows. Native game hints are unchanged.",
            ["default_preset"] = "Default preset",
            ["title"] = "Preset details",
            ["page_title"] = "Troop composition",
            ["page_open_failed"] = "Could not open settings. Edits cancelled. Keep the log and report the issue; do not keep retrying.",
            ["page_help"] = "Search troops, set percentages, then save.",
            ["page_targets"] = "Target troops",
            ["page_quota"] = "Count",
            ["page_dropdown"] = "Select troop",
            ["page_select_preset"] = "Select preset",
            ["page_current_preset"] = "Current: {NAME}",
            ["page_preset_number"] = "{PAGE}/{PAGES}",
            ["page_number"] = "{PAGE}/{PAGES} · Types: {COUNT}",
            ["page_remove"] = "Remove",
            ["editor_open"] = "Composition settings",
            ["editor_name"] = "Preset name",
            ["editor_capacity"] = "Manual capacity",
            ["editor_search"] = "Search troops",
            ["editor_search_placeholder"] = "Enter troop name",
            ["editor_ratio"] = "Ratio %",
            ["editor_save"] = "Save and use",
            ["editor_cancel"] = "Cancel",
            ["editor_new"] = "New preset",
            ["editor_copy"] = "Copy preset",
            ["editor_delete"] = "Delete preset",
            ["editor_confirm_delete"] = "Confirm delete",
            ["editor_next_preset"] = "Next preset",
            ["editor_next_target"] = "Next target",
            ["editor_remove"] = "Remove target",
            ["editor_next_match"] = "Next result",
            ["editor_add"] = "Add result",
            ["editor_auto"] = "Capacity: auto (click)",
            ["editor_manual"] = "Capacity: manual (click)",
            ["editor_new_name"] = "New preset",
            ["editor_copy_name"] = "Preset copy",
            ["editor_no_targets"] = "No targets. Search and add troops.",
            ["editor_target"] = "Target {INDEX}/{COUNT}: {NAME} ({ID})",
            ["editor_unavailable_troop"] = "Troop unavailable",
            ["editor_searching"] = "Preparing troop search…",
            ["editor_no_matches"] = "No matching regular troops.",
            ["editor_match"] = "Result {INDEX}/{COUNT}: {NAME} ({ID})",
            ["editor_preview"] = "Available {CAPACITY} · Assigned {ASSIGNED}% · Free {FREE}\nHeroes reserved {HEROES} · Unassigned {PERCENT}%",
            ["editor_preview_over"] = "Manual capacity exceeds game limit!\nAvailable {CAPACITY} · Assigned {ASSIGNED}% · Free {FREE} · Heroes {HEROES}",
            ["editor_error_InvalidPercentageText"] = "Enter a valid decimal percentage without grouping separators or excessive precision.",
            ["editor_error_InvalidPercentage"] = "Each percentage must be between 0 and 100.",
            ["editor_error_PercentageTotalExceeded"] = "Total exceeds 100%. Adjust before saving or switching presets.",
            ["editor_error_InvalidCapacityText"] = "Capacity must be an integer from 0 to 2147483647.",
            ["editor_error_PresetNameRequired"] = "Enter a preset name.",
            ["editor_error_ConfigurationTextTooLong"] = "Preset name or troop ID is too long.",
            ["editor_error_DuplicateTarget"] = "This troop is already a target.",
            ["editor_error_LastPresetRequired"] = "Keep at least one preset.",
            ["editor_error_PresetNotFound"] = "Preset no longer exists. Select another.",
            ["editor_error_StaleEditSession"] = "Configuration changed. Cancel and reopen settings to avoid overwriting newer data.",
            ["editor_error_CapacityUnavailable"] = "Capacity is updating. Please wait.",
            ["editor_error_SearchTooLong"] = "Search is limited to 128 characters.",
            ["editor_error_fallback"] = "Cannot save now. Check inputs or cancel and reopen settings.",
            ["close"] = "Hide preset details",
            ["waiting"] = "Updating composition…",
            ["unavailable"] = "Composition data unavailable. Please wait.",
            ["incomplete"] = "Some troop data could not be verified.",
            ["unknown"] = "Unverified",
            ["configuration_preserved"] = "Configuration is damaged or unsupported. Original data preserved; editing paused. Using a temporary empty preset.",
            ["configuration_unavailable"] = "Configuration read or sync failed. Editing and writes paused. Keep the original save and check the log.",
            ["scheme"] = "Preset: {NAME}",
            ["capacity"] = "Plan capacity {PLAN} / Game limit {LIMIT}",
            ["members"] = "Members {MEMBERS} / Heroes {HEROES} / Wounded {WOUNDED}",
            ["soldiers"] = "Soldiers {SOLDIERS} / Available capacity {CAPACITY}",
            ["targets"] = "Target troops {ACTIVE} / Training {TRAINING}",
            ["deficit"] = "Composition shortfall {DEFICIT} / Target-type shortfall {FINAL}",
            ["free"] = "Free slots {SLOTS} / Used {USED} / Excess {OVER}",
            ["ratio"] = "Unassigned {PERCENT}% / Non-target troops {NONTARGET}",
            ["uncertain"] = "Unassigned {UNASSIGNED} / Unverified members {UNRESOLVED}",
            ["prisoners"] = "Prisoners {PRISONERS} / Identified potential reinforcements {POTENTIAL}",
            ["prisoner_types"] = "Prisoner targets {TARGET} / Unique precursors {PREDECESSOR} / Shared {AMBIGUOUS}",
            ["prisoner_other"] = "Non-target prisoners {OTHER} / Unknown {UNKNOWN} / Heroes {HEROES}",
            ["prisoner_ready"] = "Recruitable toward targets: {READY}",
            ["prisoner_target"] = "[T] Target",
            ["prisoner_training"] = "[^] Trainable",
            ["prisoner_unresolved"] = "[?] Unverified",
            ["prisoner_heading"] = "{NAME}\nTroop ID: {ID}\nPrisoners {COUNT} / Wounded {WOUNDED}",
            ["prisoner_target_hint"] = "Target-type prisoners: potential reinforcements only. Not yet recruited; excluded from troop counts.",
            ["prisoner_training_hint"] = "After recruitment, these prisoners can theoretically train toward one target. Not counted as member training yet.",
            ["prisoner_ambiguous_hint"] = "These prisoners can theoretically reach several targets. Each counts once as potential reinforcement; member training shares do not apply to prisoners or count them toward multiple targets.",
            ["prisoner_unresolved_hint"] = "Catalog missing or route invalid. Target identity cannot be verified; excluded from identified potential reinforcements. Known routes are diagnostic only.",
            ["prisoner_direction"] = "Possible target: {NAME} ({ID})",
            ["prisoner_ready_hint"] = "Current recruitable counts are unverified. Use the native recruitment UI; potential reinforcements are not currently recruitable counts.",
            ["prisoner_boundary"] = "Prisoners do not use member slots or count as target troops, training, or reserved heroes, and reduce neither shortfall. Wounded are included once. Upgrade paths show theoretical reachability, not current recruitment, upgrade, or resource eligibility. This mod does not recruit or transfer troops.",
            ["empty"] = "No targets. Add troops in composition settings.",
            ["overflow"] = "Over plan {PLAN} / Over game limit {GAME} / Hero overflow {HEROES}",
            ["hint"] = "Current counts include target troops and effective lower-tier training. Shared troops are split by reachable target percentages. Prisoners are excluded.",
            ["target_title"] = "Troop ratios and counts",
            ["target_previous"] = "Previous",
            ["target_next"] = "Next",
            ["target_page"] = "{PAGE}/{PAGES} · Types: {TOTAL}",
            ["target_name"] = "{NAME} ({PERCENT}%)",
            ["target_counts"] = "Target {QUOTA} / Actual {ACTUAL}",
            ["target_gaps"] = "Plan shortfall {DEFICIT} / Target-type shortfall {FINAL} / Excess {EXCESS}",
            ["target_missing"] = "Target is missing or invalid in the current catalog. Counts cannot be verified; percentages and quotas are retained.",
            ["target_partial"] = "Some members are unverified. Training and shortfalls use identified data only; check overview warnings.",
            ["target_hint"] = "{NAME} ({ID})\nRatio {PERCENT}% · Target {QUOTA} · Actual {ACTUAL}\nActual includes target troops and assigned lower tiers. Shared troops are split by reachable target percentages; prisoners are excluded.\n{NOTICE}",
            ["member_target"] = "[T] Target",
            ["member_training"] = "[^] Training",
            ["member_ambiguous"] = "[Y] No ratio",
            ["member_assigned"] = "[Y] Auto training",
            ["member_nontarget"] = "[!] Non-target",
            ["member_overflow"] = "[!] Excess",
            ["member_unresolved"] = "[?] Unverified",
            ["member_heading"] = "{NAME}\nTroop ID: {ID}\nMembers {COUNT} / Wounded {WOUNDED}",
            ["member_target_hint"] = "Target troop: counts toward this target's existing troops, never again as training for another target.",
            ["member_training_hint"] = "Unique-target training: this row's members count toward that target's training total.",
            ["member_ambiguous_hint"] = "Shared training: split by reachable target percentages. Counted {ASSIGNED} / Uncounted {UNASSIGNED}. No split if all reachable percentages are zero. Integer rounding; no double counting.",
            ["member_nontarget_hint"] = "Non-target troop: not selected and cannot reach any preset target through the loaded upgrade tree. Excluded from target counts.",
            ["member_target_excess_hint"] = "A target receiving this row's troops exceeds its quota. Counts include existing target troops and proportionally assigned lower tiers. Only some shared directions may be over quota; the whole row is not necessarily surplus. Each direction is listed below.",
            ["member_unresolved_hint"] = "Cannot verify: catalog missing or upgrade route invalid. Not treated as confirmed non-target and no route is guessed. Members still use free capacity. Known routes are diagnostic only, not automatically counted as training.",
            ["member_direction"] = "\nTarget {NAME} ({ID})\nQuota {QUOTA} / Existing {ACTIVE} / Training {TRAINING}\nPlan shortfall {DEFICIT} / Target-type shortfall {FINAL} / Excess {EXCESS}",
            ["member_direction_assigned"] = "\nFrom this source, proportionally counted here: {COUNT}",
            ["member_more"] = "Other theoretically reachable targets: {COUNT}. See the overview for full target statistics.",
            ["member_partial"] = "Some catalog entries or members are unverified. Statistics use identified data; unknown target counts are not treated as zero.",
            ["member_boundary"] = "Training means theoretical upgrade-tree reachability, not that skills, resources, or current upgrade conditions are met. Composition shortfall subtracts target troops and effective training; target-type shortfall subtracts target troops only. Wounded are already included. Prisoners reduce neither shortfall."
        };

        public static string EditorError(string issue)
        { string key = "editor_error_" + issue; return Get(Defaults.ContainsKey(key) ? key : "editor_error_fallback"); }

        private static readonly Dictionary<PlannerLanguage, TranslationCatalog> Catalogs = new Dictionary<PlannerLanguage, TranslationCatalog>();
        private static PlannerLanguage selectedLanguage;
        private static TranslationCatalog selectedCatalog;
        internal static void PrepareLanguage(PlannerLanguage language)
        {
            if (language == PlannerLanguage.FollowGame || language == PlannerLanguage.English) return;
            lock (Catalogs)
            {
                if (Catalogs.ContainsKey(language)) return;
                TranslationCatalog catalog = null;
                try
                {
                    string[] codes = { "", "", "CNs", "JP", "KO", "SP", "FR", "DE", "RU" };
                    using (var stream = typeof(PlannerText).Assembly.GetManifestResourceStream(
                        "TroopCompositionPlanner.Languages." + codes[(int)language] + ".xml"))
                        catalog = TranslationCatalog.Load(stream);
                }
                catch (Exception exception) { new PlannerLog().Error("LanguageCatalogUnavailable", exception); }
                Catalogs.Add(language, catalog);
            }
        }
        internal static void SetLanguage(PlannerLanguage language)
        {
            lock (Catalogs) Catalogs.TryGetValue(language, out selectedCatalog);
            selectedLanguage = language;
        }
        internal static TextObject Create(string key)
        {
            if (selectedLanguage == PlannerLanguage.FollowGame)
                return new TextObject("{=tcp_" + key + "}" + Defaults[key]);
            string translated;
            return new TextObject(selectedCatalog != null && selectedCatalog.TryGet("tcp_" + key, out translated) ? translated : Defaults[key]);
        }

        internal static string PresetName(string value)
        {
            // Resolve only the built-in default token; never translate or rewrite a player's name.
            return value == "{=tcp_default_preset}默认方案" || value == "{=tcp_default_preset}Default preset"
                ? Get("default_preset") : value ?? "";
        }

        public static string Get(string key, params object[] replacements)
        {
            var text = Create(key);
            for (int i = 0; i < replacements.Length; i += 2)
                text.SetTextVariable((string)replacements[i], replacements[i + 1].ToString());
            return text.ToString();
        }
    }
}
