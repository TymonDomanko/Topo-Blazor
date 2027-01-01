namespace Topo.Model.Login
{
    // Asks Cognito to end a session: the refresh token stops working, and so do the access tokens that came from it
    public class RevokeTokenModel
    {
        public string? Token { get; set; }
        public string? ClientId { get; set; }
    }
}
