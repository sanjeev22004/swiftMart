using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using ProductApi.infa.Data;

namespace ProductApi.infa.Repositories
{
    internal class  ProductRepository(ProductDbContext context) : IProduct
    
    {
        public async Task<Response> CreateAsync(Product entity)
        {
            try { 
                //check if product already exit
                var getProduct = await GetByAsunc(_=>_.Name.Equals(entity.Name));
                if (getProduct != null)
                {
                    return neew Response(false, $"{entity.Name")
                }
            }
            catch(Exception ex){
                return new Response(false, "error");
            }
        }

    }
}
