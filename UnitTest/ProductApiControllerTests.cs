using Assignment.Controllers;
using Assignment.Models;
using Assignment.Utilities;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Claims;
using System.Threading.Tasks;

namespace Assignment.Tests
{
    [TestClass]
    public class ProductApiControllerTests
    {
        private Mock<ApplicationDbContext> _mockContext;
        private Mock<IWebHostEnvironment> _mockWebHostEnvironment;
        private Mock<GeminiApiClient> _mockGeminiApiClient;

        // Mocks cho DbSets
        private Mock<DbSet<Products>> _mockProductDbSet;
        private Mock<DbSet<Category>> _mockCategoryDbSet;
        private Mock<DbSet<OrderDetail>> _mockOrderDetailDbSet;

        private ProductApiController _controller;

        // Helper để tạo mock DbSet
        private static Mock<DbSet<T>> CreateMockDbSet<T>(List<T> sourceList) where T : class
        {
            var queryable = sourceList.AsQueryable();
            var mockDbSet = new Mock<DbSet<T>>();

            mockDbSet.As<IQueryable<T>>().Setup(m => m.Provider).Returns(queryable.Provider);
            mockDbSet.As<IQueryable<T>>().Setup(m => m.Expression).Returns(queryable.Expression);
            mockDbSet.As<IQueryable<T>>().Setup(m => m.ElementType).Returns(queryable.ElementType);
            mockDbSet.As<IQueryable<T>>().Setup(m => m.GetEnumerator()).Returns(() => queryable.GetEnumerator());

            // Setup cho FirstOrDefaultAsync (ví dụ)
            mockDbSet.Setup(m => m.FindAsync(It.IsAny<object[]>()))
                .ReturnsAsync((object[] keyValues) =>
                    sourceList.FirstOrDefault(e => (e as Products)?.Id == (long)keyValues[0] || (e as Category)?.Id == (long)keyValues[0]));

            // Setup cho Add
            mockDbSet.Setup(m => m.Add(It.IsAny<T>())).Callback<T>(sourceList.Add);
            // Setup cho Remove
            mockDbSet.Setup(m => m.Remove(It.IsAny<T>())).Callback<T>(e => sourceList.Remove(e));

            return mockDbSet;
        }

        [TestInitialize]
        public void Setup()
        {
            // 1. Khởi tạo Mocks cho các Dependency
            _mockContext = new Mock<ApplicationDbContext>(new DbContextOptions<ApplicationDbContext>());
            _mockWebHostEnvironment = new Mock<IWebHostEnvironment>();

            // Mock GeminiApiClient (giả sử nó có một constructor mặc định hoặc bạn có thể mock interface của nó)
            _mockGeminiApiClient = new Mock<GeminiApiClient>(/*... các tham số constructor nếu có ...*/);

            // 2. Chuẩn bị dữ liệu giả (Fake Data)
            var productsData = new List<Products>
            {
                new Products { Id = 1, Name = "Bánh Mì", Description = "Bánh mì thịt", Price = 20000, Stock = 100, CategoryId = 1, OrderDetails = new List<OrderDetail>() },
                new Products { Id = 2, Name = "Phở Bò", Description = "Phở tái", Price = 50000, Stock = 50, CategoryId = 2, OrderDetails = new List<OrderDetail>() },
                new Products { Id = 3, Name = "Cơm Tấm", Description = "Cơm sườn", Price = 30000, Stock = 0, CategoryId = 1, OrderDetails = new List<OrderDetail>() }
            };

            var productInOrderData = new Products { Id = 4, Name = "Bún Chả", Description = "Hà Nội", Price = 40000, Stock = 20, CategoryId = 2, OrderDetails = new List<OrderDetail> { new OrderDetail() } };
            productsData.Add(productInOrderData);


            var categoriesData = new List<Category>
            {
                new Category { Id = 1, Name = "Đồ ăn sáng" },
                new Category { Id = 2, Name = "Món nước" }
            };

            // 3. Khởi tạo Mocks cho DbSets
            _mockProductDbSet = CreateMockDbSet(productsData);
            _mockCategoryDbSet = CreateMockDbSet(categoriesData);

            // 4. Liên kết Mocks DbSet với Mock Context
            _mockContext.Setup(c => c.Products).Returns(_mockProductDbSet.Object);
            _mockContext.Setup(c => c.Categories).Returns(_mockCategoryDbSet.Object);

            // 5. Khởi tạo Controller với các dependency đã được mock
            _controller = new ProductApiController(_mockContext.Object, _mockWebHostEnvironment.Object, _mockGeminiApiClient.Object);

            // Giả lập HttpContext và User (nếu cần cho [Authorize])
            var user = new ClaimsPrincipal(new ClaimsIdentity(new Claim[]
            {
                new Claim(ClaimTypes.Name, "testadmin"),
            }, "mock"));

            _controller.ControllerContext = new ControllerContext()
            {
                HttpContext = new DefaultHttpContext() { User = user }
            };
        }

        #region GET Tests (2 Tests)

        [TestMethod]
        public void Get_WithNoSearchText_ReturnsAllProducts()
        {
            // Arrange (Đã setup trong TestInitialize)

            // Act
            var result = _controller.Get(null);

            // Assert
            Assert.IsInstanceOfType(result, typeof(JsonResult));
            var jsonResult = result as JsonResult;
            var data = jsonResult.Value as List<Products>;
            Assert.AreEqual(4, data.Count); // Bao gồm cả sản phẩm test (Bún Chả)
        }

        [TestMethod]
        public void Get_WithValidSearchText_ReturnsFilteredProducts()
        {
            // Arrange
            string searchText = "Bánh";

            // Act
            var result = _controller.Get(searchText);

            // Assert
            Assert.IsInstanceOfType(result, typeof(JsonResult));
            var jsonResult = result as JsonResult;
            var data = jsonResult.Value as List<Products>;
            Assert.AreEqual(1, data.Count);
            Assert.AreEqual("Bánh Mì", data[0].Name);
        }

        #endregion

        #region CREATE Tests (5 Tests)

        [TestMethod]
        public async Task Create_WithValidProduct_ReturnsSuccess()
        {
            // Arrange
            var validProduct = new ProductBase
            {
                Name = "Sản phẩm mới",
                Description = "Mô tả",
                Ingredients = "Thành phần",
                Price = 10000,
                Stock = 10,
                Discount = 0,
                PreparationTime = 5,
                Calories = 100,
                CategoryId = 1,
                ProductImage = new Mock<IFormFile>().Object // Giả lập file, nhưng logic upload tĩnh rất khó test
            };

            // Giả lập Category tồn tại
            _mockCategoryDbSet.Setup(m => m.FirstOrDefault(c => c.Id == validProduct.CategoryId)).Returns(new Category { Id = 1, Name = "Test" });

            // Act
            var result = await _controller.Create(validProduct);

            // Assert
            Assert.IsInstanceOfType(result, typeof(JsonResult));
            dynamic data = (result as JsonResult).Value;
            Assert.AreEqual("CREATE_PRODUCT_SUCCESS", data.code);
            _mockProductDbSet.Verify(m => m.Add(It.IsAny<Products>()), Times.Once()); // Kiểm tra có gọi Add
            _mockContext.Verify(m => m.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once()); // Kiểm tra có gọi SaveChanges
        }

        [TestMethod]
        public async Task Create_WithMissingName_ReturnsUnprocessableEntity()
        {
            // Arrange
            var invalidProduct = new ProductBase { Description = "Mô tả", Ingredients = "Thành phần", Price = 100 }; // Thiếu Name

            // Act
            var result = await _controller.Create(invalidProduct);

            // Assert
            Assert.IsInstanceOfType(result, typeof(UnprocessableEntityObjectResult));
            var objectResult = result as UnprocessableEntityObjectResult;
            dynamic data = objectResult.Value;
            Assert.AreEqual("INPUT_DATA_ERROR", data.code);
            Assert.IsTrue((data.message as string).Contains("tên sản phẩm"));
        }

        [TestMethod]
        public async Task Create_WithNegativePrice_ReturnsUnprocessableEntity()
        {
            // Arrange
            var invalidProduct = new ProductBase { Name = "Test", Description = "Mô tả", Ingredients = "Thành phần", Price = -100 }; // Giá âm

            // Act
            var result = await _controller.Create(invalidProduct);

            // Assert
            Assert.IsInstanceOfType(result, typeof(UnprocessableE`ntityObjectResult));
            dynamic data = (result as UnprocessableEntityObjectResult).Value;
            Assert.AreEqual("INPUT_DATA_ERROR", data.code);
            Assert.AreEqual("Vui lòng nhập giá sản phẩm lớn hơn hoặc bằng 0", data.message);
        }

        [TestMethod]
        public async Task Create_WithInvalidImageMimeType_ReturnsInputDataError()
        {
            // Arrange
            var mockFile = new Mock<IFormFile>();
            mockFile.Setup(f => f.ContentType).Returns("application/pdf"); // Sai loại file
            mockFile.Setup(f => f.Length).Returns(1024);

            var productWithBadFile = new ProductBase
            {
                Name = "Sản phẩm",
                Description = "Mô tả",
                Ingredients = "Thành phần",
                Price = 10000,
                Stock = 10,
                CategoryId = 1,
                ProductImage = mockFile.Object
            };

            // Act
            var result = await _controller.Create(productWithBadFile);

            // Assert
            Assert.IsInstanceOfType(result, typeof(JsonResult)); // Controller của bạn trả về Json, không phải 422
            dynamic data = (result as JsonResult).Value;
            Assert.AreEqual("INPUT_DATA_ERROR", data.code);
            Assert.AreEqual("Chỉ cho phép tải lên các tệp tin ảnh", data.message);
        }

        [TestMethod]
        public async Task Create_WithNonExistentCategory_ReturnsUnprocessableEntity()
        {
            // Arrange
            var productWithBadCategory = new ProductBase
            {
                Name = "Sản phẩm",
                Description = "Mô tả",
                Ingredients = "Thành phần",
                Price = 10000,
                Stock = 10,
                CategoryId = 99, // ID danh mục không tồn tại
                ProductImage = new Mock<IFormFile>().Object
            };

            // Giả lập Category KHÔNG tồn tại
            _mockCategoryDbSet.Setup(m => m.FirstOrDefault(c => c.Id == 99)).Returns((Category)null);

            // Act
            var result = await _controller.Create(productWithBadCategory);

            // Assert
            Assert.IsInstanceOfType(result, typeof(UnprocessableEntityObjectResult));
            dynamic data = (result as UnprocessableEntityObjectResult).Value;
            Assert.AreEqual("INPUT_DATA_ERROR", data.code);
            Assert.AreEqual("Danh mục không tồn tại", data.message);
        }

        #endregion

        #region UPDATE Tests (2 Tests)

        [TestMethod]
        public async Task Update_WithNonExistentId_ReturnsNotFound()
        {
            // Arrange
            var productData = new ProductBase { Name = "Cập nhật" /*...các trường khác...*/ };
            long nonExistentId = 999;

            // Giả lập FirstOrDefault trả về null
            _mockProductDbSet.Setup(m => m.FirstOrDefault(p => p.Id == nonExistentId)).Returns((Products)null);

            // Act
            var result = await _controller.Update(nonExistentId, productData);

            // Assert
            Assert.IsInstanceOfType(result, typeof(NotFoundObjectResult));
            dynamic data = (result as NotFoundObjectResult).Value;
            Assert.AreEqual("INPUT_DATA_ERROR", data.code);
            Assert.AreEqual("Sản phẩm không tồn tại", data.message);
        }

        [TestMethod]
        public async Task Update_WithValidData_ReturnsSuccess()
        {
            // Arrange
            long existingId = 1; // ID của "Bánh Mì"
            var productData = new ProductBase
            {
                Name = "Bánh Mì Chảo",
                Description = "Mô tả mới",
                Ingredients = "Trứng, pate",
                Price = 35000,
                Stock = 50,
                Discount = 5,
                PreparationTime = 10,
                Calories = 500,
                CategoryId = 1,
                IsPublish = true
            };

            // Giả lập tìm thấy sản phẩm
            var existingProduct = _mockContext.Object.Products.First(p => p.Id == existingId);
            _mockProductDbSet.Setup(m => m.FirstOrDefault(p => p.Id == existingId)).Returns(existingProduct);

            // Giả lập tìm thấy danh mục
            _mockCategoryDbSet.Setup(m => m.FirstOrDefault(c => c.Id == productData.CategoryId)).Returns(new Category { Id = 1 });


            // Act
            var result = await _controller.Update(existingId, productData);

            // Assert
            Assert.IsInstanceOfType(result, typeof(JsonResult));
            dynamic data = (result as JsonResult).Value;
            Assert.AreEqual("UPDATE_PRODUCT_SUCCESS", data.code);
            _mockContext.Verify(m => m.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once()); // Kiểm tra có gọi Save
            Assert.AreEqual("Bánh Mì Chảo", existingProduct.Name); // Kiểm tra dữ liệu đã được cập nhật
            Assert.AreEqual(35000, existingProduct.Price);
        }

        #endregion

        #region DELETE Tests (3 Tests)

        [TestMethod]
        public void Delete_WithNonExistentId_ReturnsNotFound()
        {
            // Arrange
            long nonExistentId = 999;
            _mockProductDbSet.Setup(m => m.FirstOrDefault(p => p.Id == nonExistentId)).Returns((Products)null);

            // Act
            var result = _controller.Delete(nonExistentId);

            // Assert
            Assert.IsInstanceOfType(result, typeof(NotFoundObjectResult));
        }

        [TestMethod]
        public void Delete_ProductInUse_ReturnsUnprocessableEntity()
        {
            // Arrange
            long productIdInUse = 4; // ID của "Bún Chả" (đã setup có OrderDetails)

            // Cần mock Include. Đây là phần phức tạp.
            // Trong TestInitialize, chúng ta đã setup productInOrderData với 1 OrderDetail
            var productInUse = _mockContext.Object.Products.First(p => p.Id == productIdInUse);

            // Setup cho Include().FirstOrDefault()
            _mockProductDbSet.As<IQueryable<Products>>().Setup(m => m.Provider)
               .Returns(new TestAsyncQueryProvider<Products>(_mockContext.Object.Products.AsQueryable().Provider));

            _mockProductDbSet.Setup(m => m.Include(It.IsAny<string>())).Returns(_mockProductDbSet.Object);
            _mockProductDbSet.Setup(m => m.FirstOrDefault(p => p.Id == productIdInUse)).Returns(productInUse);


            // Act
            var result = _controller.Delete(productIdInUse);

            // Assert
            Assert.IsInstanceOfType(result, typeof(UnprocessableEntityObjectResult));
            dynamic data = (result as UnprocessableEntityObjectResult).Value;
            Assert.AreEqual("INPUT_DATA_ERROR", data.code);
            Assert.IsTrue((data.message as string).Contains("vẫn còn đơn hàng"));
        }

        [TestMethod]
        public void Delete_ValidProduct_ReturnsSuccess()
        {
            // Arrange
            long validProductId = 1; // "Bánh Mì", không có OrderDetails
            var productToDelete = _mockContext.Object.Products.First(p => p.Id == validProductId);

            _mockProductDbSet.Setup(m => m.Include(It.IsAny<string>())).Returns(_mockProductDbSet.Object);
            _mockProductDbSet.Setup(m => m.FirstOrDefault(p => p.Id == validProductId)).Returns(productToDelete);

            // Act
            var result = _controller.Delete(validProductId);

            // Assert
            Assert.IsInstanceOfType(result, typeof(JsonResult));
            dynamic data = (result as JsonResult).Value;
            Assert.AreEqual("DELETE_PRODUCT_SUCCESS", data.code);
            _mockProductDbSet.Verify(m => m.Remove(productToDelete), Times.Once());
            _mockContext.Verify(m => m.SaveChanges(), Times.Once());
        }

        #endregion
    }
}
