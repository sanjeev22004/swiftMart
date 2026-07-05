using Microsoft.EntityFrameworkCore;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using SwiftMart.Services.SearchAPI.Models;

namespace SwiftMart.Services.SearchAPI.Data
{
    public class SearchDbContext : DbContext
    {
        public SearchDbContext(DbContextOptions<SearchDbContext> options) : base(options)
        {
        }

        public DbSet<SearchProduct> SearchProducts { get; set; }
        
        // Map to the existing "Products" table created by ProductAPI
        public DbSet<ProductSource> Products { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            // Exclude ProductSource from migrations since the Products table already exists
            modelBuilder.Entity<ProductSource>().ToTable("Products", t => t.ExcludeFromMigrations());
        }
    }

    [Table("Products")]
    public class ProductSource
    {
        [Key]
        public int ProductId { get; set; }
        public string Name { get; set; }
        public double Price { get; set; }
        public string Description { get; set; }
        public string CategoryName { get; set; }
        public string? ImageUrl { get; set; }
    }
}
