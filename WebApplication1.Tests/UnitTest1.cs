
using WebApplication1.Services;


namespace WebApplication1.Tests;



public class CardValidatorTests
{
    
    [Theory]
[InlineData("411111111117", false)]      
[InlineData("4111111111119", true)]    
[InlineData("41111111111114", true)]  
[InlineData("4111abcd11111111", false)]
[InlineData(null,false)]
[InlineData("4111", false)]
    public void karttest(string kart,bool beklenen)
    {
       var validator = new CardValidator();

        var sonuc = validator.IsValid(kart);

        Assert.Equal(beklenen,sonuc);
    }
 
}