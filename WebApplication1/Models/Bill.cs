namespace WebApplication1.Models;

public class Bill
{
    public int Id { get; set; }
    public string SubscriberNo { get; set; } = "";
    public string Type { get; set; } = "";
    public decimal Amount { get; set; }
    public bool IsPaid { get; set; }
}
