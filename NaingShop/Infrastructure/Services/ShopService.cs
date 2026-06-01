using Microsoft.EntityFrameworkCore;
using NaingShop.Core.Interfaces;
using NaingShop.Core.Models;

namespace NaingShopApp.Infrastructure.Services;

public class ShopService : IShopService
{
    private readonly NaingShopDb _context;

    public ShopService(NaingShopDb context)
    {
        _context = context;
    }

    // ၁။ ရောင်းရန်ရှိသော ကုန်ပစ္စည်းအားလုံးကို ဆွဲထုတ်ခြင်း (ဖျက်မထားသော ပစ္စည်းများ)
    public async Task<List<Product>> GetAllProductsAsync()
    {
        return await _context.Products
            .Where(p => !p.IsDelete)
            .OrderByDescending(p => p.StockQuantity > 0) // စတော့ခ်ရှိတာကို အပေါ်တင်မည်
            .ToListAsync();
    }

    // ၂။ ပစ္စည်းတစ်ခုချင်းစီ၏ အသေးစိတ်ကို ID ဖြင့် ရှာဖွေခြင်း
    public async Task<Product?> GetProductByIdAsync(Guid productId)
    {
        return await _context.Products
            .FirstOrDefaultAsync(p => p.ProductId == productId && !p.IsDelete);
    }

    // ၃။ ဝယ်ယူသူမှ Checkout / Order တင်ခြင်း Logic (E-Commerce ၏ အဓိကအသက်သွေးကြော)
    public async Task<bool> PlaceOrderAsync(string customerName, string customerPhone, List<OrderItemInput> items)
    {
        if (items == null || !items.Any() || string.IsNullOrEmpty(customerName) || string.IsNullOrEmpty(customerPhone))
            return false;

        // SQL Transaction စတင်ခြင်း (Concurrency စစ်ဆေးစဉ် ဒေတာမမှားယွင်းစေရန် ACID Property သုံးခြင်း)
        using var transaction = await _context.Database.BeginTransactionAsync();

        try
        {
            decimal totalAmount = 0;
            var orderId = Guid.NewGuid();

            // Auto Invoice Number ထုတ်ခြင်း (INV-YYYYMMDD-Random)
            string invoiceNo = "INV-" + DateTime.Now.ToString("yyyyMMdd") + "-" + new Random().Next(1000, 9999);

            // Master Order Entity ကို အရင်တည်ဆောက်ခြင်း
            var order = new Order
            {
                OrderId = orderId,
                OrderInvoice = invoiceNo,
                CustomerName = customerName,
                CustomerPhone = customerPhone,
                TotalAmount = 0, // အောက်တွင် ကာတွက်ပြီးမှ Update လုပ်မည်
                OrderStatus = "Pending",
                CreatedBy = customerName,
                CreatedDateTime = DateTime.Now,
                IsDelete = false
            };

            // ဝယ်ယူသည့် ပစ္စည်းတစ်ခုချင်းစီကို ပတ်စစ်ခြင်း Loop
            foreach (var item in items)
            {
                // ဒေတာဘေ့စ်ထဲမှ ပစ္စည်းကို လက်ရှိစတော့ခ်နှင့်တကွ ဆွဲထုတ်ခြင်း
                var product = await _context.Products
                    .FirstOrDefaultAsync(p => p.ProductId == item.ProductId && !p.IsDelete);

                // ပစ္စည်းမရှိလျှင် သို့မဟုတ် ဝယ်မည့်အရေအတွက်က လက်ကျန်စတော့ခ်ထက် ပိုများနေလျှင် Transaction ကို ပယ်ဖျက်ရန်
                if (product == null || product.StockQuantity < item.Quantity)
                {
                    await transaction.RollbackAsync();
                    return false; // စတော့ခ် မလောက်ပါက ဝယ်ယူမှု ကျရှုံးမည်
                }

                // 🌟 [အဓိက Logic] စတော့ခ်အရေအတွက်ကို နှုတ်ပစ်ခြင်း
                product.StockQuantity -= item.Quantity;
                product.ModifiedDateTime = DateTime.Now;
                product.ModifiedBy = "System_Checkout";

                // စုစုပေါင်း ကျသင့်ငွေ တွက်ချက်ခြင်း
                decimal itemTotal = product.Price * item.Quantity;
                totalAmount += itemTotal;

                // Detail Table (OrderItems) ထဲသို့ ဒေတာထည့်ရန် ပြင်ဆင်ခြင်း
                var orderItem = new OrderItem
                {
                    OrderItemId = Guid.NewGuid(),
                    OrderId = orderId,
                    ProductId = product.ProductId,
                    Quantity = item.Quantity,
                    UnitPrice = product.Price,
                    CreatedBy = customerName,
                    CreatedDateTime = DateTime.Now,
                    IsDelete = false
                };

                _context.OrderItems.Add(orderItem);
            }

            // Master Order ရဲ့ စုစုပေါင်းကျသင့်ငွေကို အပြီးသတ် Update လုပ်ပြီး DB ထဲသွင်းခြင်း
            order.TotalAmount = totalAmount;
            _context.Orders.Add(order);

            // ဒေတာဘေ့စ်ထဲသို့ အပြောင်းအလဲများ အားလုံး သိမ်းဆည်းခြင်း
            await _context.SaveChangesAsync();

            // အားလုံး အဆင်ပြေမှ ဒေတာဘေ့စ်ထဲသို့ အတည်ပြု သွင်းလိုက်ခြင်း (Commit)
            await transaction.CommitAsync();
            return true;
        }
        catch (Exception)
        {
            // Error တစ်ခုခု တက်ခဲ့ပါက နဂိုအတိုင်း ပြန်ပြင်ခြင်း (Rollback)
            await transaction.RollbackAsync();
            return false;
        }
    }

    // ၄။ မိမိဝယ်ယူခဲ့ဖူးသော Order ရာဇဝင်များကို ဖုန်းနံပါတ်ဖြင့် ပြန်ကြည့်ခြင်း
    public async Task<List<Order>> GetOrderHistoryByPhoneAsync(string customerPhone)
    {
        return await _context.Orders
            .Include(o => o.OrderItems) // Detail Table ကိုပါ ဆွဲထုတ်ခြင်း (Eager Loading)
                .ThenInclude(oi => oi.Product) // Product အမည်ပါ သိချင်၍ ဆက်ချိတ်ခြင်း
            .Where(o => o.CustomerPhone == customerPhone && !o.IsDelete)
            .OrderByDescending(o => o.CreatedDateTime)
            .ToListAsync();
    }
}