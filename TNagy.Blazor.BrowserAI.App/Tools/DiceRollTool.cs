using System.Globalization;
using System.Text.Json;
using TNagy.Blazor.BrowserAI.Chat;

namespace TNagy.Blazor.BrowserAI.App.Tools;

/// <summary>An example tool: the model calls it to roll a die. Add tools to <c>BrowserModelOptions.Tools</c> or pass them to a chat.</summary>
public sealed class DiceRollTool : IBrowserTool
{
    public string Name => "roll_dice";

    public string Description => "Rolls a fair die with the given number of sides and returns the result as a number.";

    public string ArgumentsSchema => """
        {"type":"object","properties":{"sides":{"type":"integer","minimum":2,"maximum":100,"description":"Number of sides, from 2 to 100."}},"required":["sides"]}
        """;

    public Task<string> InvokeAsync(JsonElement arguments, CancellationToken ct)
    {
        // A failure thrown here is reported to the model as a tool error, so it can correct its call.
        var sides = arguments.TryGetProperty("sides", out var value) && value.TryGetInt32(out var parsed) ? parsed : 6;
        if (sides is < 2 or > 100)
        {
            throw new ArgumentOutOfRangeException(nameof(arguments), sides, "sides must be between 2 and 100.");
        }

        var roll = Random.Shared.Next(1, sides + 1);
        return Task.FromResult(roll.ToString(CultureInfo.InvariantCulture));
    }
}
