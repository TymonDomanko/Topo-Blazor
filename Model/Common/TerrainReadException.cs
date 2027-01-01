namespace Topo.Model.Common
{
    // Terrain did not give a list that was asked for, which is not the same as the list being empty
    public class TerrainReadException : Exception
    {
        public TerrainReadException(string what, int statusCode) : base($"Couldn't read {what} from Terrain.")
        {
            StatusCode = statusCode;
        }

        // 0 when there was no answer at all
        public int StatusCode { get; }

        // The person is not allowed to read it, so trying again would not help
        public bool Refused => StatusCode == 403;

        // Terrain's lists come as "results"; an error comes as a message without them
        public static bool IsList(string body) => body.Contains("\"results\"");
    }
}
