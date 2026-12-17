using Topo.Services;

namespace Topo
{
    public class DisplaySpinnerAutomaticallyHttpMessageHandler : DelegatingHandler
    {
        private readonly SpinnerService _spinnerService;
        public DisplaySpinnerAutomaticallyHttpMessageHandler(SpinnerService spinnerService)
        {
            _spinnerService = spinnerService;
        }
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            if (_spinnerService.IsQuiet)
            {
                return await base.SendAsync(request, cancellationToken);
            }

            _spinnerService.Show();
            try
            {
                return await base.SendAsync(request, cancellationToken);
            }
            finally
            {
                _spinnerService.Hide();
            }
        }
    }
}
