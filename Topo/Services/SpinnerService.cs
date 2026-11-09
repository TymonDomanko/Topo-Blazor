namespace Topo.Services
{
    public class SpinnerService
    {
        private static readonly AsyncLocal<bool> Quietly = new AsyncLocal<bool>();

        // Work that carries on in the background, and tells the page what it is doing itself, calls this so that its requests do not
        // cover the page with the spinner. It lasts for the rest of that work only.
        public void BeQuiet() => Quietly.Value = true;
        public bool IsQuiet => Quietly.Value;

        public event Action OnShow;
        public event Action OnHide;

        public void Show()
        {
            _requests++;
            _version++;
            if (!_visible)
            {
                _visible = true;
                OnShow?.Invoke();
            }
        }

        public void Hide()
        {
            if (_requests > 0)
            {
                _requests--;
            }
            // other requests are still running, or there is nothing showing
            if (_requests > 0 || !_visible)
            {
                return;
            }

            var version = ++_version;
            _ = HideAfterDelay(version);
        }

        private async Task HideAfterDelay(int version)
        {
            await Task.Delay(HideDelayMilliseconds);
            if (version == _version && _requests == 0 && _visible)
            {
                _visible = false;
                OnHide?.Invoke();
            }
        }
    }
}
