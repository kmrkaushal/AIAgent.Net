using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.SemanticKernel;
using Microsoft.SemanticKernel.Embeddings;
using RAG_LeavePolicy;

var builder = Kernel.CreateBuilder();

var config = new ConfigurationBuilder()
    .AddJsonFile("appsettings.json", optional: false)
    .AddEnvironmentVariables()
    .Build();

// Bind/configure Settings via DI is optional here; remove the failing Configure call

builder.AddAzureOpenAITextEmbeddingGeneration(
           deploymentName: config["AzureOpenAI:Embedding"]!,
           endpoint: config["AzureOpenAI:Endpoint"]!,
           apiKey: config["AzureOpenAI:ApiKey"]!
       );
builder.AddAzureOpenAIChatCompletion(
          deploymentName: config["AzureOpenAI:LLM"]!,
          endpoint: config["AzureOpenAI:Endpoint"]!,
          apiKey: config["AzureOpenAI:ApiKey"]!
      );

var kernel = builder.Build();

var embeddings = kernel.GetRequiredService<ITextEmbeddingGenerationService>();
var database = new Database(config["Postgres:ConnectionString"]!);
await database.InitializeAsync();

var documentService = new DocumentService();
var store = new VectorStoreService(config["Postgres:ConnectionString"]!);
var rag = new RagService(kernel, embeddings, store, int.Parse(config["Rag:TopK"]!));

var chunkSize = int.Parse(config["Rag:ChunkSize"] ?? "1000");
var chunkOverlap = int.Parse(config["Rag:ChunkOverlap"] ?? "200");

Console.WriteLine("==============================================");
Console.WriteLine(" REAL RAG + SEMANTIC KERNEL + PGVECTOR");
Console.WriteLine("==============================================\n");

while (true)
{
    Console.WriteLine("1. Index PDF");
    Console.WriteLine("2. Ask question");
    Console.WriteLine("3. Exit");
    Console.Write("Select: ");

    var option = Console.ReadLine();
    Console.WriteLine();

    if (option == "1")
    {
        Console.Write("Enter PDF path: ");
        var path = Console.ReadLine();

        if (string.IsNullOrWhiteSpace(path)) { Console.WriteLine("Path is required.\n"); continue; }

        try
        {
            var fullPath = Path.GetFullPath(path);
            Console.WriteLine("Extracting text...");
            var text = documentService.ExtractPdfText(fullPath);
            var chunks = documentService.Chunk(text, chunkSize, chunkOverlap);
            var hash = documentService.ComputeSha256(fullPath);

            if (await store.FindDocumentByHashAsync(hash) is not null)
            {
                Console.WriteLine("Document already exists. Skipping duplicate.\n");
                continue;
            }

            var documentId = await store.InsertDocumentAsync(Path.GetFileName(fullPath), hash);
            Console.WriteLine($"Generating embeddings for {chunks.Count} chunks...");

            for (var i = 0; i < chunks.Count; i++)
            {
                var embedding = await embeddings.GenerateEmbeddingAsync(chunks[i]);
                await store.InsertChunkAsync(documentId, i + 1, chunks[i], embedding);
                Console.Write($"\rIndexed {i + 1}/{chunks.Count}");
            }

            Console.WriteLine("\nDocument indexed successfully.\n");
        }
        catch (Exception ex) { Console.WriteLine($"Indexing failed: {ex.Message}\n"); }
    }
    else if (option == "2")
    {
        Console.Write("Question: ");
        var question = Console.ReadLine();
        if (string.IsNullOrWhiteSpace(question)) { Console.WriteLine(); continue; }

        try
        {
            Console.WriteLine("\nSearching ...");
            Console.WriteLine("\nAnswer:");
            Console.WriteLine(await rag.AskAsync(question));
        }
        catch (Exception ex) { Console.WriteLine($"RAG failed: {ex.Message}"); }

        Console.WriteLine();
    }
    else if (option == "3") break;
}