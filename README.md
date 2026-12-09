# Bill Payment System

Elektrik, su ve doğalgaz faturalarını abone numarasıyla sorgulayıp sanal kartla ödeme yapılan web uygulaması. Çukurova Üniversitesi CEN317 Engineering Design dersi dönem projesi (3 kişilik ekip).

## Özellikler
- Abone numarasıyla ödenmemiş fatura sorgulama (harici mock servisten)
- Sanal kartla ödeme (Luhn algoritmasıyla kart doğrulama)
- Ödeme kaydı ve harici servis bildirimi tek transaction içinde (ACID). Servis hata verirse kayıt geri alınır (rollback)
- Çift ödeme engelleme
- Ödeme sonrası PDF makbuz üretimi (QuestPDF)
- Ödeme geçmişi sayfası

## Teknolojiler
C#, .NET 8, ASP.NET Core MVC, ASP.NET Core Web API (mock servis), Entity Framework Core, SQLite, QuestPDF

## Proje yapısı
- `WebApplication1`: ana web uygulaması (Controllers, Models, Views, Services, Data)
- `MockBillProvider`: sahte fatura servisi (REST API)

## Çalıştırma
İki ayrı terminal penceresi gerekir.

1. Mock servis:
```
cd MockBillProvider
dotnet run --urls http://localhost:5224
```

2. Ana site:
```
cd WebApplication1
dotnet ef database update
dotnet watch
```

3. Tarayıcıda siteyi aç, `/Bill` sayfasında `1001`, `1002` veya `1003` abone numarasını sorgula.

Test kartı: `4111 1111 1111 1111` (gerçek kart numarası kullanmayın).

> Mock servis faturaları bellekte tutar, yeniden başlatılınca sıfırlanır. Ödeme kayıtları SQLite veritabanında kalıcıdır.

## Ekran görüntüleri
(buraya eklenecek)

## Ekip
- Şerif Ahrez: ACID transaction, mock servis senkronizasyonu, çift ödeme engelleme, kart doğrulama
- Zeynep Ceren Akkılınç: PDF makbuz servisi, ödeme sonuç ekranı
- Elif Nur Aslan: ödeme geçmişi, arayüz, xUnit testleri
