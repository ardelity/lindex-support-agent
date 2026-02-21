using LitiumOrderAgent.Bot;
using LitiumOrderAgent.Engine;
using LitiumOrderAgent.Engine.Tools;
using Microsoft.Agents.Builder;
using Microsoft.Agents.Hosting.AspNetCore;
using Microsoft.Agents.Storage;
using Microsoft.Extensions.AI;
using OpenAI;

var builder = WebApplication.CreateBuilder(args);

// Register LLM client (swappable via config)
builder.Services.AddSingleton<IChatClient>(sp =>
{
    var config = sp.GetRequiredService<IConfiguration>();
    var apiKey = config["OpenAI:ApiKey"] ?? throw new InvalidOperationException("OpenAI:ApiKey is required");
    var model = config["OpenAI:Model"] ?? "gpt-4o";

    var client = new OpenAIClient(apiKey)
        .GetChatClient(model)
        .AsIChatClient();

    return new ChatClientBuilder(client)
        .UseFunctionInvocation()
        .Build();
});

// Register tool clients
builder.Services.AddHttpClient();
builder.Services.AddSingleton<LitiumClient>();
builder.Services.AddSingleton<AppInsightsClient>();
builder.Services.AddSingleton<OrderAgent>();

// Register AgentApplication options and the bot
builder.AddAgentApplicationOptions();
builder.AddAgent<OrderBot>();

builder.Services.AddSingleton<IStorage, MemoryStorage>();

// Configure auth and controllers
builder.Services.AddControllers();
builder.Services.AddAgentAspNetAuthentication(builder.Configuration);

var app = builder.Build();

app.UseAuthentication();
app.UseAuthorization();

app.MapGet("/", () => "Litium Order Agent");

var incomingRoute = app.MapPost("/api/messages", async (HttpRequest request, HttpResponse response,
    IAgentHttpAdapter adapter, IAgent agent, CancellationToken cancellationToken) =>
{
    await adapter.ProcessAsync(request, response, agent, cancellationToken);
});

if (!app.Environment.IsDevelopment())
{
    incomingRoute.RequireAuthorization();
}
else
{
    app.Urls.Add("http://localhost:3978");
}

app.Run();
