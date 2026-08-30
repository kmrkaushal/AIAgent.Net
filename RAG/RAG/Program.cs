
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.SemanticKernel;
using Microsoft.SemanticKernel.ChatCompletion;
using Microsoft.SemanticKernel.Embeddings;

class Program
{
    static async Task Main()
    {
    
        // 1. Create Semantic Kernel
        var builder = Kernel.CreateBuilder();

        var config = new ConfigurationBuilder()
            .AddJsonFile("appsettings.json", optional: false)
            .AddEnvironmentVariables()
            .Build();

        builder.Services.Configure<Settings>(config);

        builder.AddAzureOpenAIChatCompletion(
            deploymentName: config["AzureOpenAI:LLM"]!,
            endpoint: config["AzureOpenAI:Endpoint"]!,
            apiKey: config["AzureOpenAI:ApiKey"]!
        );

        builder.AddAzureOpenAITextEmbeddingGeneration(
            deploymentName: config["AzureOpenAI:Embedding"]!,
            endpoint: config["AzureOpenAI:Endpoint"]!,
            apiKey: config["AzureOpenAI:ApiKey"]!
        );

        var kernel = builder.Build();

        var chatService =kernel.GetRequiredService<IChatCompletionService>();
        var embeddingService =kernel.GetRequiredService<ITextEmbeddingGenerationService>();
        
        // 2. Our knowledge base
        var documents = new[]
        {
            """
            Employees are entitled to 24 days of annual leave per calendar year.
            Annual leave can be used for vacation, personal commitments, or other
            planned time away from work. Employees should submit their leave request
            through the employee portal at least three working days in advance.
            Leave requests are subject to manager approval and business requirements.
            Unused annual leave may be carried forward to the following year according
            to the company's leave policy.
            """,

            """
            Employees who are sick should inform their manager as soon as possible
            and record sick leave through the employee portal. A medical certificate
            may be required for extended periods of absence. Sick leave is separate
            from the employee's annual leave entitlement.
            """,

            """
            Employees can work from home up to two days per week under the company's
            flexible work policy. Employees should coordinate their remote working
            days with their manager and team. Remote work must not affect customer
            commitments, team collaboration, or business operations.
            """,

            """
            Employees working remotely are expected to remain available during normal
            working hours, attend scheduled meetings, and have a reliable internet
            connection. Company information must be accessed only through approved
            devices and secure company systems when working from home.
            """
        };

        
        // 3. Generate embeddings for documents
        Console.WriteLine("Creating document embeddings...");
        var documentEmbeddings = new List<DocumentWithEmbedding>();

        foreach (var document in documents)
        {
            var embedding =await embeddingService.GenerateEmbeddingAsync(document);

            documentEmbeddings.Add(
                new DocumentWithEmbedding
                {
                    Text = document,
                    Embedding = embedding
                });
        }

        Console.WriteLine("Documents indexed.");
        Console.WriteLine();
        Console.WriteLine("==============================================");
        Console.WriteLine("       Company Policy RAG Assistant");
        Console.WriteLine("==============================================");
        Console.WriteLine("Ask questions continuously.");
        Console.WriteLine("Type 'quit' or 'exit', or press ESC to stop.");
        Console.WriteLine();

        
        // 4. Continuous question loop        
        while (true)
        {
            Console.Write("Ask a question: ");

            var question = ReadQuestion();
            if (question == null)
            {
                Console.WriteLine();
                Console.WriteLine("Exiting...");
                break;
            }
            question = question.Trim();
            if (string.IsNullOrWhiteSpace(question))
            {
                Console.WriteLine("Please enter a question.");
                Console.WriteLine();
                continue;
            }
            if (question.Equals("quit", StringComparison.OrdinalIgnoreCase) ||
                question.Equals("exit", StringComparison.OrdinalIgnoreCase) ||
                question.Equals("q", StringComparison.OrdinalIgnoreCase))
            {
                Console.WriteLine();
                Console.WriteLine("Goodbye!");
                break;
            }

            try
            {                
                // 5. Generate embedding for the question               
                Console.WriteLine();
                Console.WriteLine("Creating question embedding...");

                var questionEmbedding =
                    await embeddingService.GenerateEmbeddingAsync(question);

               // 6. Find top relevant documents
                const double similarityThreshold = 0.50;
                const int topK = 3;

                var relevantDocuments =
                    documentEmbeddings
                        .Select(document => new
                        {
                            Document = document,
                            Similarity = CosineSimilarity(
                                questionEmbedding,
                                document.Embedding)
                        })
                        .Where(x => x.Similarity >= similarityThreshold)
                        .OrderByDescending(x => x.Similarity)
                        .Take(topK)
                        .ToList();

                Console.WriteLine();
                Console.WriteLine("Retrieved context:");

                if (!relevantDocuments.Any())
                {
                    Console.WriteLine("No sufficiently relevant documents found.");
                    Console.WriteLine();
                    continue;
                }

                foreach (var item in relevantDocuments)
                {
                    Console.WriteLine($"Similarity: {item.Similarity:F4}");
                }

                // 7. Build combined RAG context
                var context = string.Join(
                    "\n\n--- DOCUMENT ---\n\n",
                    relevantDocuments.Select(x => x.Document.Text));

                var prompt = $"""
                        You are a company policy assistant.

                        Answer the user's question using ONLY the information
                        contained in the provided context.

                        Rules:
                        - Use all relevant information from the context.
                        - If the answer requires information from multiple documents,
                          combine the information.
                        - Do not make up or assume information.
                        - If the answer is not present in the context, say:
                          "I don't know based on the available company policies."

                        Context:
                        {context}

                        Question:
                        {question}

                        Answer:
                        """;

                
                // 8. Ask the LLM
                var chatHistory = new ChatHistory();
                chatHistory.AddUserMessage(prompt);
                var response =
                    await chatService.GetChatMessageContentAsync(
                        chatHistory,
                        kernel: kernel);

                
                // 9. Display answer
                Console.WriteLine();
                Console.WriteLine("Answer:");
                Console.WriteLine("--------------------------------");
                Console.WriteLine(response.Content);
                Console.WriteLine("--------------------------------");
                Console.WriteLine();
            }
            catch (Exception ex)
            {
                Console.WriteLine();
                Console.WriteLine($"Error: {ex.Message}");
                Console.WriteLine();
            }
        }
    }

    
    // Read question and detect ESC
    static string? ReadQuestion()
    {
        var input = new List<char>();

        while (true)
        {
            var key = Console.ReadKey(intercept: true);

            // ESC
            if (key.Key == ConsoleKey.Escape)
            {
                return null;
            }

            // ENTER
            if (key.Key == ConsoleKey.Enter)
            {
                Console.WriteLine();
                return new string(input.ToArray());
            }

            // BACKSPACE
            if (key.Key == ConsoleKey.Backspace)
            {
                if (input.Count > 0)
                {
                    input.RemoveAt(input.Count - 1);

                    Console.Write("\b \b");
                }

                continue;
            }

            // Normal character
            if (!char.IsControl(key.KeyChar))
            {
                input.Add(key.KeyChar);
                Console.Write(key.KeyChar);
            }
        }
    }

    
    // Cosine similarity
    static double CosineSimilarity(ReadOnlyMemory<float> vectorA,ReadOnlyMemory<float> vectorB)
    {
        var a = vectorA.Span;
        var b = vectorB.Span;

        if (a.Length != b.Length)
        {
            throw new ArgumentException(
                "Vectors must have the same dimensions.");
        }

        double dotProduct = 0;
        double magnitudeA = 0;
        double magnitudeB = 0;

        for (var i = 0; i < a.Length; i++)
        {
            dotProduct += a[i] * b[i];

            magnitudeA += a[i] * a[i];

            magnitudeB += b[i] * b[i];
        }

        if (magnitudeA == 0 || magnitudeB == 0)
        {
            return 0;
        }

        return dotProduct /
               (Math.Sqrt(magnitudeA) *
                Math.Sqrt(magnitudeB));
    }
}
