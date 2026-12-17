var builder = WebApplication.CreateBuilder(args);
var app = builder.Build();

var bills = new List<BillDto>
{
    new(1, "1001", "Elektrik", 350.75m, false),
    new(2, "1002", "Su", 120m, false),
    new(3, "1003", "Doğalgaz", 480.5m, false),
    new(4, "1221", "Elektrik", 1580m, false),
    new(5, "1004", "Su", 215.40m, false),
    new(6, "1005", "Doğalgaz", 765.25m, false),
    new(7, "1006", "Elektrik", 412.90m, false),
    new(8, "1007", "Su", 135m, false),
    new(9, "1008", "Doğalgaz", 910.60m, false),
    new(10, "1009", "Elektrik", 289.99m, false),
};

app.MapGet("/api/bills/{subscriberNo}", (string subscriberNo)  =>
{ 
var result = new List<BillDto>();
    for(int i = 0; i < bills.Count; i++)
    {
        if( subscriberNo == bills[i].SubscriberNo && !bills[i].IsPaid)
        {
            result.Add(bills[i]);
        }

    }
    if (result.Count == 0)
    return Results.NotFound();

return Results.Ok(result);
   
});
app.MapPost("/api/bills/{subscriberNo}/mark-paid", (string subscriberNo) =>
   {  
   for(int i = 0 ;i < bills.Count; i++)
       {
           if( subscriberNo == bills[i].SubscriberNo && !bills[i].IsPaid)
           {
               bills[i] = bills[i] with { IsPaid = true };
                return Results.Ok();
           }
           
       }   return Results.NotFound();
      });
app.Run();

record BillDto(int Id, string SubscriberNo, string Type, decimal Amount, bool IsPaid);
