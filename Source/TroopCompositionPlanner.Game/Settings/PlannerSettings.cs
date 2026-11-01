using MCM.Abstractions.Attributes;
using MCM.Abstractions.Attributes.v2;
using MCM.Abstractions.Base.Global;
using MCM.Common;
using TaleWorlds.Localization;

namespace TroopCompositionPlanner.Game.Settings
{
    public sealed class PlannerLanguageChoice
    {
        private readonly string nativeName;
        public PlannerLanguageChoice(string nativeName) { this.nativeName = nativeName; }
        public override string ToString() => nativeName ?? new TextObject("{=tcp_mcm_follow_game}Follow game").ToString();
    }

    // MCM owns the global JSON file and its edit/save/cancel lifecycle.
    public sealed class PlannerSettings : AttributeGlobalSettings<PlannerSettings>
    {
        public override string Id => "TroopCompositionPlanner.Global.v1";
        public override string DisplayName => "Troop Composition Planner";
        public override string FolderName => "TroopCompositionPlanner";
        public override string FormatType => "json2";

        [SettingPropertyDropdown("{=tcp_mcm_language}Mod language", Order = 0, RequireRestart = false,
            HintText = "{=tcp_mcm_language_hint}Only changes this mod. Troop names and the MCM menu keep the game language. Save to apply.")]
        [SettingPropertyGroup("{=tcp_mcm_general}General", GroupOrder = 0)]
        public Dropdown<PlannerLanguageChoice> Language { get; set; } = new Dropdown<PlannerLanguageChoice>(new[] {
            new PlannerLanguageChoice(null), new PlannerLanguageChoice("English"), new PlannerLanguageChoice("简体中文"),
            new PlannerLanguageChoice("日本語"), new PlannerLanguageChoice("한국어"), new PlannerLanguageChoice("Español"),
            new PlannerLanguageChoice("Français"), new PlannerLanguageChoice("Deutsch"), new PlannerLanguageChoice("Русский")
        }, 0);

        [SettingPropertyBool("{=tcp_mcm_soldiers}Show soldier labels", Order = 1, RequireRestart = false,
            HintText = "{=tcp_mcm_soldiers_hint}Show this mod's labels on soldiers. Hiding them does not change composition statistics.")]
        [SettingPropertyGroup("{=tcp_mcm_display}Display", GroupOrder = 1)]
        public bool ShowSoldierLabels { get; set; } = true;

        [SettingPropertyBool("{=tcp_mcm_prisoners}Show prisoner labels", Order = 2, RequireRestart = false,
            HintText = "{=tcp_mcm_prisoners_hint}Show target and trainable prisoner labels. Does not affect native recruitment.")]
        [SettingPropertyGroup("{=tcp_mcm_display}Display", GroupOrder = 1)]
        public bool ShowPrisonerLabels { get; set; } = true;

        [SettingPropertyBool("{=tcp_mcm_excess}Show yellow excess warning", Order = 3, RequireRestart = false,
            HintText = "{=tcp_mcm_excess_hint}Show the separate yellow excess label when soldier labels are enabled. Keep the original target or training label.")]
        [SettingPropertyGroup("{=tcp_mcm_display}Display", GroupOrder = 1)]
        public bool ShowExcess { get; set; } = true;

        [SettingPropertyBool("{=tcp_mcm_hints}Show detailed hover hints", Order = 4, RequireRestart = false,
            HintText = "{=tcp_mcm_hints_hint}Control detailed hints for troop labels and preset rows. Native game hints are unchanged.")]
        [SettingPropertyGroup("{=tcp_mcm_display}Display", GroupOrder = 1)]
        public bool ShowDetailedHints { get; set; } = true;
    }
}
