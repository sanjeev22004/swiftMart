using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using SwiftMart.Services.ProductAPI.Data;

namespace SwiftMart.Services.ProductAPI.Migrations;

[DbContext(typeof(AppDbContext))]
[Migration("20261228000100_ExpandCatalog")]
public class ExpandCatalog : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        // The initial migration inserted explicit IDs without advancing the sequence.
        migrationBuilder.Sql("""
            LOCK TABLE "Products" IN SHARE ROW EXCLUSIVE MODE;
            SELECT setval(pg_get_serial_sequence('"Products"', 'ProductId'),
                GREATEST((SELECT MAX("ProductId") FROM "Products"),
                         (SELECT last_value FROM "Products_ProductId_seq")), true);

            UPDATE "Products" SET "ImageUrl" = '/images/headphones.webp'
            WHERE "Name" = 'Noise-Canceling Headphones' AND "ImageUrl" LIKE 'https://placehold.co/%';

            INSERT INTO "Products" ("Name", "Price", "CategoryName", "Description", "ImageUrl")
            SELECT * FROM (VALUES
                ('Papdi Chaat', 7.50, 'Appetizer', 'Crispy papdi, chickpeas, yogurt and tamarind chutney topped with sev.', '/ProductImages/17.jpg'),
                ('Pani Puri', 6.50, 'Appetizer', 'Six crisp shells with spiced potatoes and chilled mint water.', '/ProductImages/18.jpg'),
                ('Vegetable Spring Rolls', 8.25, 'Appetizer', 'Golden rolls filled with shredded cabbage, carrots and ginger.', '/ProductImages/19.jpg'),
                ('Rasmalai', 6.75, 'Dessert', 'Soft milk dumplings in chilled saffron milk with slivered nuts.', '/ProductImages/20.jpeg'),
                ('Jalebi', 5.50, 'Dessert', 'Warm, crisp spirals dipped in fragrant cardamom syrup.', '/ProductImages/21.jpg'),
                ('Mango Lassi', 4.95, 'Drink', 'A chilled blend of ripe mango and yogurt finished with pistachios.', '/ProductImages/23.jpg')
            ) AS sample(name, price, category, description, image)
            WHERE NOT EXISTS (SELECT FROM "Products" p WHERE lower(p."Name") = lower(sample.name));
            """);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        // Products may now be referenced by carts or orders. Keep them on rollback.
    }
}
