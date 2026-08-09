using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.SemanticKernel;
using Microsoft.SemanticKernel.Connectors.AzureOpenAI;
using ModelContextProtocol.Client;

class Program
{
    static async Task Main()
    {
        var builder = Kernel.CreateBuilder();
        var config = new ConfigurationBuilder()
            .AddJsonFile("appsettings.json", optional: false)
            .AddEnvironmentVariables().Build();

        builder.Services.Configure<Settings>(config);
        builder.Services.AddHttpClient();

        builder.AddAzureOpenAIChatCompletion(
            deploymentName: config["AzureOpenAI:Deployment"]!,
            endpoint: config["AzureOpenAI:Endpoint"]!,
            apiKey: config["AzureOpenAI:ApiKey"]!
        );

        var kernel = builder.Build();

        // Configure HTTP transport
        var transport = new HttpClientTransport(
            new HttpClientTransportOptions
            {
                Endpoint = new Uri("http://localhost:5269/mcp")
            });

        // Create client
        await using var client = await McpClient.CreateAsync(transport);

        //// Register tools as kernel functions
        var tools = await client.ListToolsAsync();
        kernel.Plugins.AddFromFunctions("mcps", tools.Select(t => t.AsKernelFunction()));
        var settings = new AzureOpenAIPromptExecutionSettings
        {
            FunctionChoiceBehavior = FunctionChoiceBehavior.Auto()
        };

        // Invoke a prompt that uses the registered tools
        var result = await kernel.InvokePromptAsync("How many products do we have?", arguments: new KernelArguments(settings));
        Console.WriteLine(result);
    }
}