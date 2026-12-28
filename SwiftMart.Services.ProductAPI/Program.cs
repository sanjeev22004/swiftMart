using AutoMapper;
using SwiftMart.Services.ProductAPI;
using SwiftMart.Services.ProductAPI.Data;
using SwiftMart.Services.ProductAPI.Extensions;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;
using System.Text;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.

builder.Services.AddDbContext<AppDbContext>(option =>
{
    option.UseNpgsql(builder.Configuration.GetConnectionString("DefaultConnection"));
});
IMapper mapper = MappingConfig.RegisterMaps().CreateMapper();
builder.Services.AddSingleton(mapper);
builder.Services.AddAutoMapper(AppDomain.CurrentDomain.GetAssemblies());

// Configure unencrypted gRPC support for local development
AppContext.SetSwitch("System.Net.Http.SocketsHttpHandler.Http2UnencryptedSupport", true);

// Register Search gRPC Client
builder.Services.AddGrpcClient<SwiftMart.Services.SearchAPI.Grpc.SearchGrpc.SearchGrpcClient>(options =>
{
    options.Address = new Uri(builder.Configuration["GrpcUrls:SearchAPI"] ?? "http://localhost:5005");
});

builder.Services.AddHttpClient();
builder.Services.AddControllers();
// Learn more about configuring Swagger/OpenAPI at https://aka.ms/aspnetcore/swashbuckle
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(option =>
{
    option.AddSecurityDefinition(name: JwtBearerDefaults.AuthenticationScheme, securityScheme: new OpenApiSecurityScheme
    {
        Name = "Authorization",
        Description = "Enter the Bearer Authorization string as following: `Bearer Generated-JWT-Token`",
        In = ParameterLocation.Header,
        Type = SecuritySchemeType.ApiKey,
        Scheme = "Bearer"
    });
    option.AddSecurityRequirement(new OpenApiSecurityRequirement
    {
        {
            new OpenApiSecurityScheme
            {
                Reference= new OpenApiReference
                {
                    Type=ReferenceType.SecurityScheme,
                    Id=JwtBearerDefaults.AuthenticationScheme
                }
            }, new string[]{}
        }
    });
});
builder.AddAppAuthetication();

builder.Services.AddAuthorization();

var app = builder.Build();

// Configure the HTTP request pipeline.
app.UseSwagger();
app.UseSwaggerUI(c =>
{
    if (!app.Environment.IsDevelopment())
    {
        c.SwaggerEndpoint("/swagger/v1/swagger.json", "Cart API");
        c.RoutePrefix = string.Empty;
    }
});

app.UseHttpsRedirection();
app.UseAuthentication();
app.UseAuthorization();
app.UseStaticFiles();
app.MapControllers();
ApplyMigration();
app.Run();


void ApplyMigration()
{
    using var scope = app.Services.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    bool firstInstall = db.Database.GetPendingMigrations().Contains("20260628160026_InitialPostgres");
    db.Database.Migrate();

    // Only customize a brand-new demo database, before Search indexes its catalog.
    if (firstInstall && app.Configuration.GetValue<bool>("DemoMode"))
    {
        var samples = new Dictionary<int, (string Name, string Description)>
        {
            [1] = ("Samosa", "Crisp pastry filled with spiced potato and peas, served with mint chutney."),
            [2] = ("Paneer Butter Masala", "Cubes of paneer simmered in a creamy tomato and fenugreek sauce."),
            [3] = ("Gajar Halwa", "Slow-cooked carrots with milk, cardamom and a sprinkle of pistachios."),
            [4] = ("Kadhi Pakora", "Golden fritters in a tangy yogurt curry tempered with cumin and chillies.")
        };
        foreach (var item in db.Products.Where(p => p.ProductId >= 1 && p.ProductId <= 4))
        {
            var sample = samples[item.ProductId];
            item.Name = sample.Name;
            item.Description = sample.Description;
            item.ImageUrl = $"/ProductImages/{item.ProductId}.jpg";
            if (item.ProductId == 2) item.CategoryName = "Entree";
        }
        db.SaveChanges();
    }
}
