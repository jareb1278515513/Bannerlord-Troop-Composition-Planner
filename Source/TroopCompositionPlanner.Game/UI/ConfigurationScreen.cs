using System;
using System.Linq;
using TaleWorlds.Engine.GauntletUI;
using TaleWorlds.InputSystem;
using TaleWorlds.Library;
using TaleWorlds.ScreenSystem;
using TroopCompositionPlanner.Core.Presentation;

namespace TroopCompositionPlanner.Game.UI
{
    // Full-page layer on the existing party screen: never modifies the native screen stack.
    internal sealed class ConfigurationScreen
    {
        private PresetEditorViewModel editor;
        private readonly ScreenBase owner;
        private readonly DeferredPageLifecycle lifecycle = new DeferredPageLifecycle();
        private GauntletLayer layer;
        private GauntletMovieIdentifier movie;
        private ScreenLayer previousFocus;
        private bool disposed;
        internal ConfigurationScreen(PresetEditorViewModel editor, ScreenBase owner)
        { this.editor = editor; this.owner = owner; lifecycle.RequestOpen(); }
        internal void CloseFromEditor() { lifecycle.RequestClose(); }
        // Native changes run after VM callbacks have returned, on the application thread.
        internal bool Pump()
        {
            if (disposed) return true;
            if (editor == null || !editor.IsOpen || owner.IsFinalized || !ReferenceEquals(ScreenManager.TopScreen, owner)) lifecycle.RequestClose();
            if (lifecycle.BeginClose() || lifecycle.State == DeferredPageState.Closed) { Release(); return true; }
            try {
                if (lifecycle.BeginOpen()) {
                    previousFocus = ScreenManager.FocusedLayer;
                    layer = new GauntletLayer("TroopCompositionPlanner.Configuration", 300, false);
                    movie = layer.LoadMovie("TcpConfiguration", editor);
                    layer.InputRestrictions.SetInputRestrictions(true, InputUsageMask.All);
                    layer.IsFocusLayer = true; owner.AddLayer(layer); ScreenManager.TrySetFocus(layer);
                    new PlannerLog().Warning("ConfigurationLayerOpened", "Attached to current screen; no screen stack change.");
                }
                if (layer != null && ReferenceEquals(ScreenManager.FocusedLayer, layer) && layer.Input.IsKeyReleased(InputKey.Escape)) {
                    if (editor.IsPresetListOpen) editor.ExecuteClosePresetList(); else editor.ExecuteCancel();
                }
            } catch (Exception exception) {
                var failedEditor = editor; lifecycle.Fail(); Release();
                failedEditor?.ReportPageFailure(); new PlannerLog().Error("ConfigurationLayerFailed", exception); return true;
            }
            return false;
        }
        internal void Release()
        {
            if (disposed) return; disposed = true; lifecycle.Fail();
            var previous = editor; editor = null;
            var oldLayer = layer; var oldMovie = movie; layer = null; movie = null;
            bool restore = oldLayer != null && ReferenceEquals(ScreenManager.FocusedLayer, oldLayer);
            try {
                // The native owner might already have finalized its layers during campaign exit.
                if (oldLayer != null && !oldLayer.IsFinalized) {
                    try { ScreenManager.TryLoseFocus(oldLayer); }
                    finally { try { oldLayer.InputRestrictions.ResetInputRestrictions(); }
                        finally { try { if (oldMovie != null) oldLayer.ReleaseMovie(oldMovie); }
                            finally { owner.RemoveLayer(oldLayer); } } }
                }
            } catch (Exception exception) { new PlannerLog().Error("ConfigurationLayerCleanupFailed", exception); }
            finally {
                try {
                    if (restore && !owner.IsFinalized && ReferenceEquals(ScreenManager.TopScreen, owner) && ScreenManager.FocusedLayer == null &&
                        previousFocus != null && !previousFocus.IsFinalized && previousFocus.IsActive && owner.Layers.Any(l => ReferenceEquals(l, previousFocus)))
                        ScreenManager.TrySetFocus(previousFocus);
                } catch (Exception exception) { new PlannerLog().Error("ConfigurationFocusRestoreFailed", exception); }
                previousFocus = null;
                try { previous?.PageFinalized(this); }
                catch (Exception exception) { new PlannerLog().Error("ConfigurationDraftCleanupFailed", exception); }
            }
        }
    }

    internal static class ConfigurationLayerHost
    {
        private static ConfigurationScreen active;
        internal static ConfigurationScreen RequestOpen(PresetEditorViewModel editor)
        {
            if (active != null || ScreenManager.TopScreen == null) return null;
            active = new ConfigurationScreen(editor, ScreenManager.TopScreen); return active;
        }
        internal static void Tick() { if (active != null && active.Pump()) active = null; }
        internal static void Clear() { var previous = active; active = null; previous?.Release(); }
    }
}
