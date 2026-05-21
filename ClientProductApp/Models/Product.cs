using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace ClientProductApp.Models
{
    [Table("Product")]
    public class Product
    {
        [Key]
        [Column("Pid")]
        public int Id { get; set; }

        [Column("PName")]
        public string Name { get; set; } = string.Empty;

        [Column("Quantity")]
        public int Quantity { get; set; }

        [Column("Price")]
        public decimal Price { get; set; }

        [Column("Cid")]
        public int ContactId { get; set; }

        [ForeignKey("ContactId")]
        public Contact Contact { get; set; }
    }
}