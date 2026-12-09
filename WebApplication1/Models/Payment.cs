using System.Runtime.CompilerServices;
using Microsoft.AspNetCore.SignalR;

namespace WebApplication1.Models;
public class Payment
{
    public int Id { get; set;}
    public string SubscriberNo { get; set;}= "";
    public string BillType { get; set; }= "";
    public decimal Amount { get; set;} 
    public string CardLast4 { get; set;}= "";
    public DateTime PaidAt { get; set;}
    public string 	ReceiptNo { get; set; }= "";




}