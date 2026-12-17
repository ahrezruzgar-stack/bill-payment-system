using WebApplication1.Models;

namespace WebApplication1.Services;

public interface IReceiptService
{
    byte[] Create(Payment payment);
}
