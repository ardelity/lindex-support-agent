using LitiumOrderAgent.Engine;
using Microsoft.Agents.Builder;
using Microsoft.Agents.Builder.App;
using Microsoft.Agents.Builder.State;
using Microsoft.Agents.Core.Models;

namespace LitiumOrderAgent.Bot;

public class OrderBot : AgentApplication
{
    private readonly OrderAgent _orderAgent;
    private readonly ILogger<OrderBot> _logger;

    public OrderBot(AgentApplicationOptions options, OrderAgent orderAgent, ILogger<OrderBot> logger)
        : base(options)
    {
        _orderAgent = orderAgent;
        _logger = logger;

        OnActivity(ActivityTypes.Message, OnMessageAsync, rank: RouteRank.Last);
    }

    private async Task OnMessageAsync(ITurnContext turnContext, ITurnState turnState, CancellationToken cancellationToken)
    {
        var text = turnContext.Activity.Text ?? string.Empty;

        // Strip bot @mention from channel messages
        text = StripBotMention(text, turnContext.Activity);

        if (string.IsNullOrWhiteSpace(text))
        {
            await turnContext.SendActivityAsync(
                MessageFactory.Text("Please ask me a question about Litium orders."),
                cancellationToken);
            return;
        }

        _logger.LogInformation("Received query: {Query}", text);

        // Send typing indicator while processing
        await turnContext.SendActivityAsync(new Activity { Type = ActivityTypes.Typing }, cancellationToken);

        try
        {
            var response = await _orderAgent.ProcessQueryAsync(text);

            await turnContext.SendActivityAsync(
                MessageFactory.Text(response),
                cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error processing query: {Query}", text);

            await turnContext.SendActivityAsync(
                MessageFactory.Text("Sorry, something went wrong while processing your request. Please try again."),
                cancellationToken);
        }
    }

    private static string StripBotMention(string text, IActivity activity)
    {
        if (activity.Entities is not null)
        {
            foreach (var entity in activity.Entities)
            {
                if (string.Equals(entity.Type, "mention", StringComparison.OrdinalIgnoreCase)
                    && entity.Properties is { } props
                    && props.TryGetValue("mentioned", out var mentionedElement)
                    && mentionedElement.TryGetProperty("id", out var idElement)
                    && idElement.GetString() == activity.Recipient?.Id
                    && props.TryGetValue("text", out var mentionTextElement))
                {
                    var mentionText = mentionTextElement.GetString();
                    if (mentionText is not null)
                    {
                        text = text.Replace(mentionText, string.Empty, StringComparison.OrdinalIgnoreCase);
                    }
                }
            }
        }

        return text.Trim();
    }
}
