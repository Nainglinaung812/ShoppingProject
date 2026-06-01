using NaingShop.Core.Models;


namespace NaingShop.Core.Interfaces;

public interface IShopService
{
    // ၁။ ရောင်းရန်ရှိသော ကုန်ပစ္စည်းအားလုံးကို ဆွဲထုတ်ရန် (စတော့ခ်ရှိသည်များကို ဦးစားပေးမည်)
    Task<List<Product>> GetAllProductsAsync();

    // ၂။ ပစ္စည်းတစ်ခုချင်းစီ၏ အသေးစိတ်ကို ID ဖြင့် ရှာရန်
    Task<Product?> GetProductByIdAsync(Guid productId);

    // ၃။ ဝယ်ယူသူမှ Checkout (Order တင်ခြင်း) လုပ်ဆောင်ရန် (စတော့ခ် လျော့/တိုး စစ်ဆေးမှု အဓိကပါဝင်မည်)
    Task<bool> PlaceOrderAsync(string customerName, string customerPhone, List<OrderItemInput> items);

    // ၄။ မိမိဝယ်ယူခဲ့ဖူးသော Order ရာဇဝင်များကို ဖုန်းနံပါတ်ဖြင့် ပြန်ကြည့်ရန်
    Task<List<Order>> GetOrderHistoryByPhoneAsync(string customerPhone);
}

// 🛒 ဈေးဝယ်ခြင်းတောင်း (Cart) ထဲက ပစ္စည်းတွေကို သိမ်းဆည်းရန် ယာယီ Helper Class
public class OrderItemInput
{
    public Guid ProductId { get; set; }
    public int Quantity { get; set; }
}