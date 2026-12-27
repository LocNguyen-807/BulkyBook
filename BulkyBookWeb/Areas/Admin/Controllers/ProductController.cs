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
            ProductVM productVM,
            IFormFile? file)
        {
            _logger.LogInformation(
                "========== UPSERT PRODUCT STARTED ==========");

            // 1. Check incoming model
            if (productVM?.Product == null)
            {
                _logger.LogWarning(
                    "Upsert failed: ProductVM or Product is null.");

                return BadRequest();
            }

            int productId = productVM.Product.Id;

            bool isCreate = productId == 0;

            _logger.LogInformation(
                "Operation: {Operation}, ProductId: {ProductId}",
                isCreate ? "CREATE" : "UPDATE",
                productId);

            _logger.LogInformation(
                "Incoming product: Title={Title}, CategoryId={CategoryId}, HasFile={HasFile}, FileSize={FileSize}",
                productVM.Product.Title,
                productVM.Product.CategoryId,
                file != null && file.Length > 0,
                file?.Length ?? 0);

            // 2. Validate ModelState
            if (!ModelState.IsValid)
            {
                _logger.LogWarning(
                    "ModelState is INVALID. ProductId: {ProductId}",
                    productId);

                foreach (var entry in ModelState)
                {
                    foreach (var error in entry.Value.Errors)
                    {
                        _logger.LogWarning(
                            "ModelState Error - Field: {Field}, Error: {Error}",
                            entry.Key,
                            !string.IsNullOrWhiteSpace(error.ErrorMessage)
                                ? error.ErrorMessage
                                : error.Exception?.Message);
                    }
                }

                await PopulateCategoryListAsync(productVM);

                return View(productVM);
            }

            _logger.LogInformation(
                "ModelState is VALID.");

            string? oldImageUrl = null;
            string? newImageUrl = null;

            bool databaseSaved = false;

            try
            {
                // 3. Retrieve existing product when updating
                if (!isCreate)
                {
                    _logger.LogInformation(
                        "Retrieving existing product. ProductId: {ProductId}",
                        productId);

                    var existingProduct =
                        await _productService.GetProductByIdAsync(productId);

                    if (existingProduct == null)
                    {
                        _logger.LogWarning(
                            "Product not found. ProductId: {ProductId}",
                            productId);

                        return NotFound();
                    }

                    oldImageUrl = existingProduct.ImageUrl;

                    _logger.LogInformation(
                        "Existing product retrieved successfully. ProductId: {ProductId}, OldImageUrl: {OldImageUrl}",
                        productId,
                        oldImageUrl);
                }

                // 4. Upload new image if provided
                if (file != null && file.Length > 0)
                {
                    _logger.LogInformation(
                        "Uploading new image to Neon Storage. FileName: {FileName}, Size: {FileSize}",
                        Path.GetFileName(file.FileName),
                        file.Length);

                    newImageUrl =
                        await _imageStorageService.UploadAsync(file);

                    productVM.Product.ImageUrl = newImageUrl;

                    _logger.LogInformation(
                        "Image uploaded successfully. ImageUrl: {ImageUrl}",
                        newImageUrl);
                }
                else if (!isCreate)
                {
                    // Keep the original image when no new file is uploaded
                    productVM.Product.ImageUrl = oldImageUrl;

                    _logger.LogInformation(
                        "No new image uploaded. Keeping existing ImageUrl.");
                }

                // 5. Create or Update product
                if (isCreate)
                {
                    _logger.LogInformation(
                        "Calling CreateProductAsync.");

                    productVM.Product.Id = 0;

                    await _productService.CreateProductAsync(
                        productVM.Product);

                    _logger.LogInformation(
                        "CreateProductAsync completed successfully.");

                    TempData["success"] =
                        "Successfully created product!";
                }
                else
                {
                    _logger.LogInformation(
                        "Calling UpdateProductAsync. ProductId: {ProductId}",
                        productId);

                    await _productService.UpdateProductAsync(
                        productVM.Product);

                    _logger.LogInformation(
                        "UpdateProductAsync completed successfully. ProductId: {ProductId}",
                        productId);

                    TempData["success"] =
                        "Successfully updated product!";
                }

                databaseSaved = true;

                _logger.LogInformation(
                    "Database operation completed successfully. ProductId: {ProductId}",
                    productId);
            }
            catch (Exception ex)
            {
                // 6. Log the actual exception
                _logger.LogError(
                    ex,
                    "UPSERT FAILED. Operation: {Operation}, ProductId: {ProductId}, DatabaseSaved: {DatabaseSaved}",
                    isCreate ? "CREATE" : "UPDATE",
                    productId,
                    databaseSaved);

                // 7. Clean up newly uploaded image if database operation failed
                if (!databaseSaved &&
                    !string.IsNullOrWhiteSpace(newImageUrl))
                {
                    try
                    {
                        _logger.LogInformation(
                            "Cleaning up newly uploaded image: {ImageUrl}",
                            newImageUrl);

                        await _imageStorageService.DeleteAsync(
                            newImageUrl);

                        _logger.LogInformation(
                            "Newly uploaded image deleted successfully.");
                    }
                    catch (Exception cleanupEx)
                    {
                        _logger.LogError(
                            cleanupEx,
                            "Failed to clean up newly uploaded image: {ImageUrl}",
                            newImageUrl);
                    }
                }

                ModelState.AddModelError(
                    string.Empty,
                    "An error occurred while saving the product. Please try again.");

                await PopulateCategoryListAsync(productVM);

                _logger.LogWarning(
                    "Returning Upsert view because the operation failed.");

                return View(productVM);
            }

            // 8. Delete old image only after database update succeeds
            if (databaseSaved &&
                !string.IsNullOrWhiteSpace(newImageUrl) &&
                !string.IsNullOrWhiteSpace(oldImageUrl) &&
                !string.Equals(
                    oldImageUrl,
                    newImageUrl,
                    StringComparison.OrdinalIgnoreCase))
            {
                try
                {
                    _logger.LogInformation(
                        "Deleting old product image: {OldImageUrl}",
                        oldImageUrl);

                    await _imageStorageService.DeleteAsync(oldImageUrl);

                    _logger.LogInformation(
                        "Old product image deleted successfully.");
                }
                catch (Exception ex)
                {
                    _logger.LogError(
                        ex,
                        "Product was saved successfully, but failed to delete old image: {OldImageUrl}",
                        oldImageUrl);
                }
            }

            _logger.LogInformation(
                "========== UPSERT PRODUCT COMPLETED. ProductId: {ProductId} ==========",
                productId);

            // 9. PRG pattern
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
