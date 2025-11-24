using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Assignment.Models
{
    public class Products
    {
        [Key]
        [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
        public long Id { get; set; }
        [Required]
        [StringLength(500)]
        public string Name { get; set; }
        [Required]
        [Column(TypeName = "nvarchar(max)")]
        public string Description { get; set; }
        [Required]
        [StringLength(600)]
        public string Path { get; set; }
        [Required]
        [Range(0, double.MaxValue)]
        public double Price { get; set; }
        [Required]
        [Range(0, long.MaxValue)]
        public long Stock { get; set; }
        [Required]
        [Range(0, long.MaxValue)]
        [DefaultValue(0)]
        public long Sold { get; set; }
        [Required]
        [Range(0, long.MaxValue)]
        public long Discount { get; set; }
        [Required]
        public bool IsPublish { get; set; }
        [Required]
        [StringLength(1000)]
        public string ProductImageUrl { get; set; }
        [Required]
        [Range(0, long.MaxValue)]
        public long PreparationTime { get; set; }
        [Required]
        [Range(0, long.MaxValue)]
        public bool IsSpicy { get; set; }
        [Required]
        [DefaultValue(false)]
        public long TotalEvaluate { get; set; } = 0;
        [Required]
        [Range(0, 5)]
        public double AverageEvaluate { get; set; } = 0;
        [Required]
        public DateTime CreatedAt { get; set; } = DateTime.Now;
        [Required]
        public DateTime UpdatedAt { get; set; } = DateTime.Now;
        public virtual Files ProductImage { get; set; }
        public string ProductImageId { get; set; }
        public virtual Categories Category { get; set; }
        public long CategoryId { get; set; }
        public virtual List<OrderDetail> OrderDetails { get; set; }
        public virtual List<Evaluates> Evaluates { get; set; }
    }
}
