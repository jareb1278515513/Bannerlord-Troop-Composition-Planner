using TaleWorlds.Library;
using TroopCompositionPlanner.Core.Presentation;

namespace TroopCompositionPlanner.Game.UI
{
    public sealed class ConfigurationPresetRow : ViewModel
    {
        private PresetEditorViewModel owner;
        private readonly string id;
        internal ConfigurationPresetRow(PresetEditorViewModel owner, string id, string name) { this.owner = owner; this.id = id; NameText = name; }
        [DataSourceProperty] public string NameText { get; }
        [DataSourceProperty] public bool CanSelect => owner != null && owner.IsEditable;
        public void ExecuteSelect() { owner?.SelectPreset(id); }
        internal void Refresh() { OnPropertyChanged(nameof(CanSelect)); }
        public override void OnFinalize() { owner = null; base.OnFinalize(); }
    }
    public sealed class ConfigurationTargetRow : ViewModel
    {
        private PresetEditorViewModel owner;
        private readonly EditorTargetInput input;
        internal ConfigurationTargetRow(PresetEditorViewModel owner, EditorTargetInput input) { this.owner = owner; this.input = input; }
        [DataSourceProperty] public string NameText => owner?.DisplayTroop(input.TroopId) ?? "";
        [DataSourceProperty] public string PercentageText {
            get => input.PercentageText;
            set { if (owner == null || !owner.IsEditable || value == input.PercentageText) return; owner.EditRatio(input, value); }
        }
        [DataSourceProperty] public string QuotaText => owner?.DisplayQuota(input.TroopId) ?? "";
        [DataSourceProperty] public bool IsEditable => owner != null && owner.IsEditable;
        [DataSourceProperty] public string RemoveText => PlannerText.Get("page_remove");
        [DataSourceProperty] public string TrainingText => PlannerText.Get("page_training");
        public void ExecuteRemove() { owner?.RemoveRow(input); }
        public void ExecuteTraining() { owner?.TrainRow(input); }
        internal void Refresh() { OnPropertyChanged(nameof(NameText)); OnPropertyChanged(nameof(QuotaText)); OnPropertyChanged(nameof(IsEditable)); }
        public override void OnFinalize() { owner = null; base.OnFinalize(); }
    }
    public sealed class ConfigurationSearchRow : ViewModel
    {
        private PresetEditorViewModel owner;
        private readonly TroopSearchEntry entry;
        private readonly int index;
        internal ConfigurationSearchRow(PresetEditorViewModel owner, TroopSearchEntry entry, int index) { this.owner = owner; this.entry = entry; this.index = index; }
        [DataSourceProperty] public string NameText => entry.Name;
        [DataSourceProperty] public string IdText => entry.Id;
        [DataSourceProperty] public bool CanSelect => owner != null && owner.CanSelectResult(entry.Id);
        public void ExecuteSelect() { owner?.SelectResult(index); }
        internal void Refresh() { OnPropertyChanged(nameof(CanSelect)); }
        public override void OnFinalize() { owner = null; base.OnFinalize(); }
    }
}
