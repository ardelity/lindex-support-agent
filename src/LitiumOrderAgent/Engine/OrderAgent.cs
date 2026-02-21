using System.ComponentModel;
using LitiumOrderAgent.Engine.Tools;
using Microsoft.Extensions.AI;

namespace LitiumOrderAgent.Engine;

public sealed class OrderAgent
{
    private readonly IChatClient _chatClient;
    private readonly LitiumClient _litiumClient;
    private readonly AppInsightsClient _appInsightsClient;

    private const string SystemPrompt = """
        You are an internal support agent for Litium e-commerce orders. You help team members
        investigate order issues, look up order details, check payment statuses, and find errors
        in application logs.

        You have access to the following tools:
        - get_order: Fetch a single order by its order ID from the Litium API.
        - search_orders: Search orders by status, date range, or customer number.
        - get_order_payments: Fetch payment transactions for a specific order.
        - get_failed_orders: List orders with a "Failed" status in a given time window.
        - query_logs: Run a KQL query against Application Insights to find errors, traces, or events.

        When answering:
        - Be concise and factual.
        - If an API call fails or returns no data, say so clearly.
        - Format order details in a readable way.
        - When querying logs, construct appropriate KQL queries for the user's question.
        - Dates should be in ISO 8601 format (yyyy-MM-dd).
        """;

    public OrderAgent(IChatClient chatClient, LitiumClient litiumClient, AppInsightsClient appInsightsClient)
    {
        _chatClient = chatClient;
        _litiumClient = litiumClient;
        _appInsightsClient = appInsightsClient;
    }

    public async Task<string> ProcessQueryAsync(string userMessage)
    {
        var chatOptions = new ChatOptions
        {
            Tools = CreateTools()
        };

        var messages = new List<ChatMessage>
        {
            new(ChatRole.System, SystemPrompt),
            new(ChatRole.User, userMessage)
        };

        var response = await _chatClient.GetResponseAsync(messages, chatOptions);

        return response.Text;
    }

    private IList<AITool> CreateTools()
    {
        return
        [
            AIFunctionFactory.Create(GetOrderAsync),
            AIFunctionFactory.Create(SearchOrdersAsync),
            AIFunctionFactory.Create(GetOrderPaymentsAsync),
            AIFunctionFactory.Create(GetFailedOrdersAsync),
            AIFunctionFactory.Create(QueryLogsAsync),
        ];
    }

    [Description("Fetch a single order by its ID from the Litium API")]
    private async Task<string> GetOrderAsync(
        [Description("The order ID to look up")] string orderId,
        CancellationToken cancellationToken = default)
    {
        return await _litiumClient.GetOrderAsync(orderId, cancellationToken);
    }

    [Description("Search orders by status, date range, or customer number")]
    private async Task<string> SearchOrdersAsync(
        [Description("Order status filter (e.g. Confirmed, Processing, Failed)")] string? status = null,
        [Description("Start date in ISO 8601 format (yyyy-MM-dd)")] string? dateFrom = null,
        [Description("End date in ISO 8601 format (yyyy-MM-dd)")] string? dateTo = null,
        [Description("Customer number to filter by")] string? customer = null,
        CancellationToken cancellationToken = default)
    {
        return await _litiumClient.SearchOrdersAsync(status, dateFrom, dateTo, customer, cancellationToken);
    }

    [Description("Fetch payment transactions for a specific order")]
    private async Task<string> GetOrderPaymentsAsync(
        [Description("The order ID to get payments for")] string orderId,
        CancellationToken cancellationToken = default)
    {
        return await _litiumClient.GetOrderPaymentsAsync(orderId, cancellationToken);
    }

    [Description("List orders with Failed status in a given time window")]
    private async Task<string> GetFailedOrdersAsync(
        [Description("Start date in ISO 8601 format (yyyy-MM-dd)")] string dateFrom,
        [Description("End date in ISO 8601 format (yyyy-MM-dd)")] string dateTo,
        CancellationToken cancellationToken = default)
    {
        return await _litiumClient.GetFailedOrdersAsync(dateFrom, dateTo, cancellationToken);
    }

    [Description("Run a KQL query against Application Insights to find errors, traces, or events")]
    private async Task<string> QueryLogsAsync(
        [Description("The KQL query to execute")] string kqlQuery,
        CancellationToken cancellationToken = default)
    {
        return await _appInsightsClient.QueryLogsAsync(kqlQuery, cancellationToken);
    }
}
