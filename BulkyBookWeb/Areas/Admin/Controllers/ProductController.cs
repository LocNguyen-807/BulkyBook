using BulkyBookBusiness.Services;
using BulkyBookBusiness.Services.iServices;
using BulkyBookDataAccess;
using BulkyBookDataAccess.Data;
using BulkyBookModels;
using BulkyBookModels.ViewModels;
using BulkyBookUtility;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using System.Reflection.Metadata;

namespace BulkyBookWeb.Areas.Admin.Controllers
{
    [Area("Admin")]
    [Authorize(Roles = SD.RoleAdmin)]
    public class ProductController : Controller
    {
        private readonly IProductService _productService;
        private readonly ICategoryService _categoryService;
        private readonly IWebHostEnvironment _webHostEnvironment;
        private readonly ILogger<ProductController> _logger;
        private readonly IImageStorageService _imageStorageService;

        public ProductController(ILogger<ProductController> logger, IProductService productService, ICategoryService categoryService, IWebHostEnvironment webHostEnvironment, IImageStorageService imageStorageService)
        {
            _logger = logger;
            _productService = productService;
            _categoryService = categoryService;
            _webHostEnvironment = webHostEnvironment;
            _imageStorageService = imageStorageService;
        }

        public async Task<IActionResult> Index()
        {
            var products = await _productService.GetAllProductsAsync();
            return View("Index", products);
        }
        

        public async Task<IActionResult> Upsert(int? id)
        {
            IEnumerable<Category> categories = await _categoryService.GetAllCategoriesAsync();
            ProductVM productVM = new()
            {
                CategoryList = categories.Select(
                c => new SelectListItem
                {
                    Text = c.Name,
                    Value = c.Id.ToString()
                }
                ),
                Product = new Product()
            };

            if (id == null || id == 0)
            {
                return View(productVM);
            }
            else
            {
                productVM.Product = await _productService.GetProductByIdAsync(id.Value);
                return View(productVM);
            }

        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [ActionName("Upsert")]
        public async Task<IActionResult> UpsertPOST(
            ProductVM productVM, IFormFile? file)
        {
            if (productVM?.Product == null)
                return BadRequest();

            if (!ModelState.IsValid)
            {
                await PopulateCategoryListAsync(productVM);
                return View(productVM);
            }

            bool isCreate = productVM.Product.Id == 0;

            string? oldImageUrl = null;
            string? newImageUrl = null;

            try
            {
                // 1. Get existing product
                if (!isCreate)
                {
                    var existingProduct =
                        await _productService.GetProductByIdAsync(
                            productVM.Product.Id);

                    if (existingProduct == null)
                        return NotFound();

                    oldImageUrl = existingProduct.ImageUrl;
                }

                // 2. Upload new image
                if (file != null && file.Length > 0)
                {
                    newImageUrl =
                        await _imageStorageService.UploadAsync(file);

                    productVM.Product.ImageUrl = newImageUrl;
                }
                else if (!isCreate)
                {
                    productVM.Product.ImageUrl = oldImageUrl;
                }

                // 3. Create or Update
                if (isCreate)
                {
                    await _productService.CreateProductAsync(
                        productVM.Product);

                    TempData["success"] =
                        "Successfully created product!";
                }
                else
                {
                    await _productService.UpdateProductAsync(
                        productVM.Product);

                    TempData["success"] =
                        "Successfully updated product!";
                }

                _logger.LogInformation(
                    "Product {ProductId} {Operation} successfully.",
                    productVM.Product.Id,
                    isCreate ? "created" : "updated");
            }
            catch (Exception ex)
            {
                _logger.LogError(
                    ex,
                    "Failed to {Operation} product. ProductId: {ProductId}",
                    isCreate ? "create" : "update",
                    productVM.Product.Id);

                // Cleanup newly uploaded image
                if (!string.IsNullOrWhiteSpace(newImageUrl))
                {
                    try
                    {
                        await _imageStorageService.DeleteAsync(
                            newImageUrl);
                    }
                    catch (Exception cleanupEx)
                    {
                        _logger.LogError(
                            cleanupEx,
                            "Failed to delete uploaded image: {ImageUrl}",
                            newImageUrl);
                    }
                }

                ModelState.AddModelError(
                    string.Empty,
                    "An error occurred while saving the product.");

                await PopulateCategoryListAsync(productVM);

                return View(productVM);
            }

            // 4. Delete old image after successful update
            if (!string.IsNullOrWhiteSpace(newImageUrl) &&
                !string.IsNullOrWhiteSpace(oldImageUrl) &&
                !string.Equals(
                    oldImageUrl,
                    newImageUrl,
                    StringComparison.OrdinalIgnoreCase))
            {
                try
                {
                    await _imageStorageService.DeleteAsync(oldImageUrl);
                }
                catch (Exception ex)
                {
                    _logger.LogError(
                        ex,
                        "Failed to delete old image: {ImageUrl}",
                        oldImageUrl);
                }
            }

            return RedirectToAction(nameof(Index));
        }


        private async Task PopulateCategoryListAsync(ProductVM productVM)
        {
            var categories = await _categoryService.GetAllCategoriesAsync();
            productVM.CategoryList = categories.Select(c => new SelectListItem
            {
                Text = c.Name,
                Value = c.Id.ToString()
            });
        }

        [HttpDelete]
        public async Task<IActionResult> Delete(int id)
        {
            if(id == null || id == 0)
            {
                return Json(new { success = false, message = "Invalid ID" });
            }
            
            Product productToBeDeleted = await _productService.GetProductByIdAsync(id);
            if (productToBeDeleted == null)
            {

                return Json(new { success = false, message = "Error while deleting" });
            }

            if (!string.IsNullOrEmpty(productToBeDeleted.ImageUrl))
            {
                var imagePath = Path.Combine(_webHostEnvironment.WebRootPath, productToBeDeleted.ImageUrl.TrimStart('\\'));

                if (System.IO.File.Exists(imagePath))
                {
                    System.IO.File.Delete(imagePath);
                }
            }

            await _productService.DeleteProductAsync(id);
            RedirectToAction("Index");
            return Json(new { success = true, message = "Successfully deleted product!" });

        }

        #region API CAllS
        [AllowAnonymous]
        public async Task<IActionResult> GetAll()
        {
            var products = await _productService.GetAllProductsAsync(true);
            return Json(new { data = products });
        }
        #endregion
    }
}
