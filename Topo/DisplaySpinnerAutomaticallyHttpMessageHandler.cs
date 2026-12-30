using Topo.Model.Cache;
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
            // a page showing what was held while it is read again says so itself, so the spinner is not put over it
            if (CacheScope.IsBehindShownData)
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
