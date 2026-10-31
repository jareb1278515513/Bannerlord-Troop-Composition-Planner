namespace TroopCompositionPlanner.Core.Presentation
{
    public enum DeferredPageState { Closed, OpenRequested, Open, CloseRequested }
    // UI callbacks only request transitions; the application pump performs native work later.
    public sealed class DeferredPageLifecycle
    {
        public DeferredPageState State { get; private set; }
        public bool RequestOpen() { if (State != DeferredPageState.Closed) return false; State = DeferredPageState.OpenRequested; return true; }
        public void RequestClose() {
            if (State == DeferredPageState.OpenRequested) State = DeferredPageState.Closed;
            else if (State == DeferredPageState.Open) State = DeferredPageState.CloseRequested;
        }
        public bool BeginOpen() { if (State != DeferredPageState.OpenRequested) return false; State = DeferredPageState.Open; return true; }
        public bool BeginClose() { if (State != DeferredPageState.CloseRequested) return false; State = DeferredPageState.Closed; return true; }
        public void Fail() { State = DeferredPageState.Closed; }
    }
}
