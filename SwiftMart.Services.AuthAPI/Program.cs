using SwiftMart.Services.AuthAPI.Data;
using SwiftMart.Services.AuthAPI.Models;
using SwiftMart.Services.AuthAPI.Service;
using SwiftMart.Services.AuthAPI.Service.IService;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
builder.Services.AddDbContext<AppDbContext>(option =>
{
    option.UseNpgsql(builder.Configuration.GetConnectionString("DefaultConnection"));
});
builder.Services.Configure<JwtOptions>(builder.Configuration.GetSection("ApiSettings:JwtOptions"));
builder.Services.AddIdentity<ApplicationUser,IdentityRole>().AddEntityFrameworkStores<AppDbContext>()
    .AddDefaultTokenProviders();
builder.Services.AddControllers();
builder.Services.AddScoped<IJwtTokenGenerator, JwtTokenGenerator>();
builder.Services.AddScoped<IAuthService, AuthService>();
// Learn more about configuring Swagger/OpenAPI at https://aka.ms/aspnetcore/swashbuckle
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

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

app.MapControllers();
ApplyMigration();
app.Run();

void ApplyMigration()
{
    using (var scope = app.Services.CreateScope())
    {
        var _db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var connectionString = builder.Configuration.GetConnectionString("DefaultConnection");
        EnsureDatabaseCreated(connectionString);

        if (_db.Database.GetPendingMigrations().Count() > 0)
        {
            _db.Database.Migrate();
        }
    }
}

void EnsureDatabaseCreated(string connectionString)
{
    var connectionBuilder = new Npgsql.NpgsqlConnectionStringBuilder(connectionString);
    var targetDatabase = connectionBuilder.Database;
    connectionBuilder.Database = "postgres";
    
    using (var connection = new Npgsql.NpgsqlConnection(connectionBuilder.ConnectionString))
    {
        connection.Open();
        using (var checkCmd = new Npgsql.NpgsqlCommand($"SELECT 1 FROM pg_database WHERE datname = '{targetDatabase}'", connection))
        {
            var exists = checkCmd.ExecuteScalar();
            if (exists == null)
            {
                using (var createCmd = new Npgsql.NpgsqlCommand($"CREATE DATABASE \"{targetDatabase}\"", connection))
                {
                    createCmd.ExecuteNonQuery();
                }
            }
        }
    }
}