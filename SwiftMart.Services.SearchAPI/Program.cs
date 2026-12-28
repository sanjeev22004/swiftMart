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

            // Backfill new products and refresh changed rows without re-embedding the entire catalog.
            var changes = db.Products.AsNoTracking().Where(p => !db.SearchProducts.Any(s =>
                s.ProductId == p.ProductId && s.Name == p.Name && s.Price == p.Price &&
                s.Description == p.Description && s.CategoryName == p.CategoryName &&
                s.ImageUrl == p.ImageUrl)).ToList();

            if (changes.Count == 0) return;
            var embedder = scope.ServiceProvider.GetRequiredService<LocalEmbedder>();
            foreach (var p in changes)
            {
                var entry = db.SearchProducts.Find(p.ProductId);
                if (entry == null)
                {
                    entry = new SearchProduct { ProductId = p.ProductId };
                    db.SearchProducts.Add(entry);
                }
                entry.Name = p.Name;
                entry.Price = p.Price;
                entry.Description = p.Description;
                entry.CategoryName = p.CategoryName;
                entry.ImageUrl = p.ImageUrl;
                var text = $"Name: {p.Name}. Description: {p.Description}. Category: {p.CategoryName}.";
                entry.Embedding = embedder.Embed(text).Values.ToArray();
            }
            db.SaveChanges();
        }
    }
    catch (Exception ex)
    {
        webApp.Logger.LogCritical(ex, "Search migration or initial indexing failed");
        throw;
    }
}
