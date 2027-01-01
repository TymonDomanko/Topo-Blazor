using Microsoft.AspNetCore.Components;
using Topo.Model.Index;
using Topo.Services;

namespace Topo.Controller
{
    public class LogoutController : ComponentBase
    {
        [Inject]
        public StorageService _storageService { get; set; }

        [Inject]
        public ILoginService _loginService { get; set; }

        [Inject]
        public NavigationManager NavigationManager { get; set; }

        // What was saved in this browser with names in it, shown once logged out so that it can be removed
        public List<string> SavedWork { get; private set; } = new List<string>();

        protected override async Task OnInitializedAsync()
        {
            if (_storageService.IsAuthenticated)
            {
                // Clears the "Remember Me" entry too - logging out needs to actually log out,
                // not just reset in-memory state that a restore would immediately repopulate.
                await _loginService.LogoutAsync();
                // Loading the page again empties what Topo holds in memory, such as members and the debug log
                NavigationManager.NavigateTo("logout", forceLoad: true, replace: true);
                return;
            }

            SavedWork = await _loginService.SavedWorkAsync();
            if (SavedWork.Count == 0)
            {
                NavigationManager.NavigateTo("login");
            }
        }

        internal async Task RemoveSavedWorkClick()
        {
            await _loginService.RemoveSavedWorkAsync();
            NavigationManager.NavigateTo("login");
        }
    }
}
