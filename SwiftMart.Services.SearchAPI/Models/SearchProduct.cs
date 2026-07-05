using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace SwiftMart.Services.SearchAPI.Models
{
    public class SearchProduct
    {
        [Key]
        [DatabaseGenerated(DatabaseGeneratedOption.None)]
        public int ProductId { get; set; }
        
        [Required]
        public string Name { get; set; }
        
        public double Price { get; set; }
        
        public string Description { get; set; }
        
        public string CategoryName { get; set; }
        
        public string? ImageUrl { get; set; }
        
        [Column(TypeName = "real[]")]
        public float[] Embedding { get; set; }
    }
}
