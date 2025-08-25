using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Product.Application.DTOs.Conversions
{
    public static class ProductConversion
    {
        public static Product ToEntity(ProductDto product) => new()
        {
            Id = product.Id,
            Name = product.Name,
            Quantity= product.Quantity,
            Price= product.Price,
        };

        public static (ProductDto,IEnumerable<ProductDto>) FromEntity(Product product,IEnumerable<Product> products)
        {
            if (product != null)
            {
                var singleProduct = new ProductDto
                    (product.Id,
                    product.Name,
                    product.Quantity,
                    product.Price);
                return (singleProduct, null);
            }

            if(products != null)
            {
                var _products = product.Select(p=>new ProductDto
                    (p.Id,
                    p.Name,
                    p.Quantity,
                    p.Price)).ToList();
                return (null,_products);
            }
            return(null , null);
        }
    }
}
