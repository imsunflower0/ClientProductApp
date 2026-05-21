using System;

namespace ClientProductApp.Models
{
    public class ProductDto
    {
        public int Pid { get; set; }
        public string PName { get; set; } = string.Empty;
        public int Quantity { get; set; }
        public decimal Price { get; set; }
        public int Cid { get; set; }
    }
}