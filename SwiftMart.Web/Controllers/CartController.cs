using SwiftMart.Web.Models;
using SwiftMart.Web.Service;
using SwiftMart.Web.Service.IService;
using SwiftMart.Web.Utility;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Newtonsoft.Json;
using System.IdentityModel.Tokens.Jwt;

namespace SwiftMart.Web.Controllers
{
    [Authorize]
    public class CartController : Controller
    {
        private readonly IConfiguration _configuration;
        private readonly ICartService _cartService;
        private readonly IOrderService _orderService;
        public CartController(ICartService cartService, IOrderService orderService, IConfiguration configuration)
        {
            _configuration = configuration;
            _cartService = cartService;
            _orderService = orderService;
        }

        public async Task<IActionResult> CartIndex()
        {
            return View(await LoadCartDtoBasedOnLoggedInUser());
        }

        public async Task<IActionResult> Checkout()
        {
            var cart = await LoadCartDtoBasedOnLoggedInUser();
            return cart.CartDetails?.Any() == true ? View(cart) : RedirectToAction(nameof(CartIndex));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [ActionName("Checkout")]
        public async Task<IActionResult> Checkout(CartDto cartDto)
        {

            var cart = await LoadCartDtoBasedOnLoggedInUser();
            if (cart.CartDetails?.Any() != true) return RedirectToAction(nameof(CartIndex));
            var demo = _configuration.GetValue<bool>("DemoMode");
            cart.CartHeader.Phone = demo ? null : cartDto.CartHeader.Phone;
            cart.CartHeader.Email = demo ? User.Identity?.Name : cartDto.CartHeader.Email;
            cart.CartHeader.Name = demo ? "Demo customer" : cartDto.CartHeader.Name;

            var response = await _orderService.CreateOrder(cart);
            if (response?.IsSuccess != true || response.Result == null)
            {
                TempData["error"] = "Your order could not be saved. Please try again.";
                return RedirectToAction(nameof(CartIndex));
            }
            var orderHeaderDto = JsonConvert.DeserializeObject<OrderHeaderDto>(response.Result.ToString()!)!;
            if (demo)
            {
                var cleared = true;
                foreach (var line in cart.CartDetails)
                    cleared &= (await _cartService.RemoveFromCartAsync(line.CartDetailsId))?.IsSuccess == true;
                TempData["success"] = cleared ? "Demo order saved. No payment was taken." : "Order saved. Check your cart for remaining items.";
                return RedirectToAction("OrderDetail", "Order", new { orderId = orderHeaderDto.OrderHeaderId });
            }

            var domain = Request.Scheme + "://" + Request.Host.Value + "/";
            var stripeResponse = await _orderService.CreateStripeSession(new StripeRequestDto
            {
                ApprovedUrl = domain + "cart/Confirmation?orderId=" + orderHeaderDto.OrderHeaderId,
                CancelUrl = domain + "cart/checkout",
                OrderHeader = orderHeaderDto
            });
            if (stripeResponse?.IsSuccess != true || stripeResponse.Result == null)
            {
                TempData["error"] = "Payment is unavailable. Your cart has been kept.";
                return RedirectToAction(nameof(CartIndex));
            }
            var session = JsonConvert.DeserializeObject<StripeRequestDto>(stripeResponse.Result.ToString()!)!;
            Response.Headers.Location = session.StripeSessionUrl;
            return new StatusCodeResult(303);
        }

        public async Task<IActionResult> Confirmation(int orderId)
        {
            ResponseDto? response = await _orderService.ValidateStripeSession(orderId);
            if (response != null && response.IsSuccess)
            {

                OrderHeaderDto orderHeader = JsonConvert.DeserializeObject<OrderHeaderDto>(Convert.ToString(response.Result));
                if (orderHeader.Status == SD.Status_Approved)
                {
                    return View(orderId);
                }
            }
            TempData["error"] = "Payment could not be confirmed. Check your orders before trying again.";
            return RedirectToAction("OrderIndex", "Order");
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Remove(int cartDetailsId)
        {
            var cart = await LoadCartDtoBasedOnLoggedInUser();
            if (cart.CartDetails?.Any(x => x.CartDetailsId == cartDetailsId) != true) return NotFound();
            ResponseDto? response = await _cartService.RemoveFromCartAsync(cartDetailsId);
            if (response != null && response.IsSuccess)
            {
                TempData["success"] = "Cart updated successfully";
                return RedirectToAction(nameof(CartIndex));
            }
            TempData["error"] = "Could not remove this item. Please try again.";
            return RedirectToAction(nameof(CartIndex));
        }




        private async Task<CartDto> LoadCartDtoBasedOnLoggedInUser()
        {
            var userId = User.Claims.Where(u => u.Type == JwtRegisteredClaimNames.Sub)?.FirstOrDefault()?.Value;
            ResponseDto? response = await _cartService.GetCartByUserIdAsnyc(userId);
            if(response!=null && response.IsSuccess)
            {
                CartDto cartDto = JsonConvert.DeserializeObject<CartDto>(Convert.ToString(response.Result));
                return cartDto;
            }
            return new CartDto();
        }
    }
}
