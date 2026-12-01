namespace TheSecret.Models.Configuration;

public class AiSettings
{
    public string Provider { get; set; } = "Gemini";

    public string Model { get; set; } = "gemini-flash-latest";

    public string ApiKey { get; set; } = "";

    public int TimeoutSeconds { get; set; } = 30;
}
