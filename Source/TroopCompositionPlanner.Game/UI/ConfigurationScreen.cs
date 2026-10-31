using System;
using TaleWorlds.Engine.GauntletUI;
using TaleWorlds.InputSystem;
using TaleWorlds.Library;
using TaleWorlds.ScreenSystem;

namespace TroopCompositionPlanner.Game.UI
{
    // A real ScreenBase on top of the party screen: independent space and input focus.
    internal sealed class ConfigurationScreen : ScreenBase
    {
        private PresetEditorViewModel editor;
        private GauntletLayer layer;
        private GauntletMovieIdentifier movie;
        private bool layerAdded, failed;
        internal ConfigurationScreen(PresetEditorViewModel editor) { this.editor = editor; }
        protected override void OnInitialize()
        {
            base.OnInitialize();
            try {
                layer = new GauntletLayer("TroopCompositionPlanner.Configuration", 300, true);
                movie = layer.LoadMovie("TcpConfiguration", editor);
                layer.InputRestrictions.SetInputRestrictions(true, InputUsageMask.All);
                layer.IsFocusLayer = true; AddLayer(layer); layerAdded = true; ScreenManager.TrySetFocus(layer);
            } catch (Exception exception) { failed = true; new PlannerLog().Error("ConfigurationPageFailed", exception); }
        }
        protected override void OnActivate()
        { base.OnActivate(); if (layerAdded && !failed) ScreenManager.TrySetFocus(layer); }
        protected override void OnFrameTick(float dt)
        {
            base.OnFrameTick(dt);
            try {
                if (failed) { editor?.ExecuteCancel(); CloseFromEditor(); return; }
                if (editor == null || !editor.IsOpen) { CloseFromEditor(); return; }
                if (layer != null && layer.Input.IsKeyReleased(InputKey.Escape)) editor.ExecuteCancel();
            } catch (Exception exception) { editor?.ExecuteCancel(); new PlannerLog().Error("ConfigurationPageTickFailed", exception); }
        }
        internal void CloseFromEditor()
        { if (ReferenceEquals(ScreenManager.TopScreen, this)) ScreenManager.PopScreen(); }
        protected override void OnFinalize()
        {
            var previous = editor; editor = null;
            try { previous?.PageFinalized(this); }
            catch (Exception exception) { new PlannerLog().Error("ConfigurationDraftCleanupFailed", exception); }
            var oldLayer = layer; var oldMovie = movie; layer = null; movie = null;
            try {
                if (oldLayer != null) {
                    try { ScreenManager.TryLoseFocus(oldLayer); }
                    finally {
                        try { oldLayer.InputRestrictions.ResetInputRestrictions(); }
                        finally { try { if (oldMovie != null) oldLayer.ReleaseMovie(oldMovie); } finally { if (layerAdded) RemoveLayer(oldLayer); layerAdded = false; } }
                    }
                }
            } catch (Exception exception) { new PlannerLog().Error("ConfigurationPageCleanupFailed", exception); }
            finally { base.OnFinalize(); }
        }
    }
}
