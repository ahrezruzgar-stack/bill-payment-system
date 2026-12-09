namespace WebApplication1.Services;

public class CardValidator
{
    public bool IsValid(string cardNumber)
    {    
        if(cardNumber == null)
        {
            return false;
        }
        // 1. Boşluk ve tireleri temizliyoruz
        string clean = "";
        for(int i = 0; i < cardNumber.Length ; i++)
        {
            if(cardNumber[i] != ' ' && cardNumber[i] != '-')
            
                clean = clean + cardNumber[i];
            
        }
        cardNumber = clean;
        // 2. Sadece rakam olmalı, en az 13 hane
        if (cardNumber.Length < 13)
            return false;

        for(int i = 0; i < cardNumber.Length ; i++){
        if(cardNumber[i] < '0' || cardNumber[i] > '9'){
        return false;}}

        int sum = 0;
        bool doubleIt = false;

        // 3. Sağdan sola git
        for (int i = cardNumber.Length - 1; i >= 0; i--)
        {   
            int digit = cardNumber[i] - '0';   // '7' karakterini 7 sayısına çevirir

            if (doubleIt)
            {
                digit *= 2;
                if (digit > 9) digit -= 9;
            }

            sum += digit;
            doubleIt = !doubleIt;   // double'ın bir sonraki durumda calışması için.
        }

        //  Toplam 10'a tam bölünüyorsa geçerli
        return sum % 10 == 0;
    }
}