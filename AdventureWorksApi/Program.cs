using AdventureWorksApi;
using AdventureWorksApi.mcpTools;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();

builder.Services.AddDbContext<AdventureWorksDbContext>(options =>
{
    options.UseSqlServer(
        builder.Configuration.GetConnectionString("AdventureWorks"));
});

builder.Services.AddEndpointsApiExplorer();

builder.Services.AddSwaggerGen();

// Add MCP server services
builder.Services
    .AddMcpServer()
    .WithHttpTransport()
    .WithTools<ProductTools>();

var app = builder.Build();

app.UseSwagger();

app.UseSwaggerUI();

app.MapControllers();

// Add MCP endpoint
app.MapMcp("/mcp");

app.Run();