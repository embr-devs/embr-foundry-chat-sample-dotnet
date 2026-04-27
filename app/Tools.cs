using System.ComponentModel;

namespace EmbrFoundryChatSample;

/// <summary>
/// Local tools the agent can invoke. These run in-process inside the
/// Embr-hosted .NET app — only the LLM inference call reaches Foundry.
/// </summary>
public static class Tools
{
    private static readonly string[] s_conditions = ["sunny", "cloudy", "rainy", "windy", "snowy"];
    private static readonly Random s_rng = new();

    [Description("Return a (fake) current weather report for demo purposes.")]
    public static string GetWeather(
        [Description("City name, e.g. 'Seattle'.")] string location)
    {
        var temp = s_rng.Next(-5, 36);
        var condition = s_conditions[s_rng.Next(s_conditions.Length)];
        return $"Weather in {location}: {condition}, {temp}°C.";
    }

    [Description("Roll a die with the given number of sides.")]
    public static string RollDice(
        [Description("Number of sides on the die.")] int sides = 6)
    {
        if (sides < 2) sides = 2;
        if (sides > 100) sides = 100;
        return $"Rolled a {s_rng.Next(1, sides + 1)} on a {sides}-sided die.";
    }
}
