using Microsoft.EntityFrameworkCore;
using ModelContextProtocol.Server;

namespace AdventureWorksApi.mcpTools
{
    [McpServerToolType]
    public class ProductTools
    {
        private readonly AdventureWorksDbContext _dbContext;
        public ProductTools(AdventureWorksDbContext dbContext)
        {
            _dbContext = dbContext;
        }

        [McpServerTool]
        public async Task<Product> SearchProducts(int id)
        {
            var product = await _dbContext.Products
                .FirstOrDefaultAsync(x => x.ProductID == id);

            if (product == null)
            {
                return new Product();
            }
            return product;
        }

        [McpServerTool]
        public async Task<List<Product>> GetAll()
        {
            var products = await _dbContext.Products.Take(50).ToListAsync();

            if (products == null)
            {
                return new List<Product>();
            }
            return products;
        }
    }
}
