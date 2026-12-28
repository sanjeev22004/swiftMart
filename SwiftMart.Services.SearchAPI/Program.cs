using Microsoft.EntityFrameworkCore;
using SmartComponents.LocalEmbeddings;
using SwiftMart.Services.SearchAPI.Data;
using SwiftMart.Services.SearchAPI.GrpcServices;
using SwiftMart.Services.SearchAPI.Models;

var builder = WebApplication.CreateBuilder(args);

// Add DbContext
builder.Services.AddDbContext<SearchDbContext>(options =>
{
    options.UseNpgsql(builder.Configuration.GetConnectionString("DefaultConnection"));
});

// Add LocalEmbedder as Singleton
builder.Services.AddSingleton<LocalEmbedder>();

// Add gRPC and Web API services
builder.Services.AddGrpc();
builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

var app = builder.Build();

// Configure the HTTP request pipeline
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseHttpsRedirection();
app.UseAuthorization();

// Map controllers and gRPC
app.MapControllers();
app.MapGrpcService<SearchGrpcService>();

// Apply Migrations and Sync products from the database on startup
ApplyMigrationAndSync(app);

app.Run();

void ApplyMigrationAndSync(WebApplication webApp)
{
    try
    {
        using (var scope = webApp.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<SearchDbContext>();

            // Run database migrations to ensure SearchProducts table is created
            if (db.Database.GetPendingMigrations().Any())
            {
                db.Database.Migrate();
            }

            // Sync with existing products from the shared table if SearchProducts table is empty
            if (!db.SearchProducts.Any())
            {
                var embedder = scope.ServiceProvider.GetRequiredService<LocalEmbedder>();
                var sourceProducts = db.Products.ToList();

                foreach (var p in sourceProducts)
                {
                    var textToEmbed = $"Name: {p.Name}. Description: {p.Description}. Category: {p.CategoryName}.";
                    var embedding = embedder.Embed(textToEmbed);

                    db.SearchProducts.Add(new SearchProduct
                    {
                        ProductId = p.ProductId,
                        Name = p.Name,
                        Price = p.Price,
                        Description = p.Description,
                        CategoryName = p.CategoryName,
                        ImageUrl = p.ImageUrl,
                        Embedding = embedding.Values.ToArray()
                    });
                }
                db.SaveChanges();
            }
        }
    }
    catch (Exception ex)
    {
        webApp.Logger.LogCritical(ex, "Search migration or initial indexing failed");
        throw;
    }
}
