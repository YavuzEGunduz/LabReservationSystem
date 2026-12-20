# Role-Based Lab Equipment Reservation System

[English](#english) | [Türkçe](#türkçe)

## English

A web application for managing reservations of shared equipment in university laboratories. Users request available time slots, lab managers approve or reject them, and the server checks conflicts, maintenance periods and capacity.

Developed for the Computer Engineering Design course.

### Roles

- **Student:** Views equipment, creates reservation requests, follows their own reservations and notifications.
- **Faculty:** Same as student, and can also create weekly recurring reservation series for courses.
- **Lab manager:** Reviews requests and manages buildings, laboratories, equipment and maintenance records.
- **Admin:** Everything a lab manager can do, plus user roles, priority settings and the audit log.

Authorization is checked on the server, not only by hiding menu items.

### Features

- Management of buildings, laboratories, equipment groups and physical units with asset codes
- Per-device operating hours, maintenance periods and weekly usage limit per user
- Reservation request, approval, rejection and cancellation
- Automatic assignment of free physical units to approved reservations (e.g. `U101-01, U101-03`)
- When a unit breaks down, the reservation is moved to another free unit; if none is free, it is cancelled and the user is notified
- Closing a building or laboratory shows the affected reservations and cancels them after confirmation
- Waitlist when capacity is full, with the nearest available time suggested
- Weekly recurring course series
- Priority score based on purpose, deadline and weekly usage; penalties for no-shows and cancellations made less than 3 hours before start
- Planning screen comparing first-come-first-served, priority order and OR-Tools
- No-show marking, excuse submission by the student and decision by the manager
- Compensation priority for system-caused cancellations
- In-app notifications and a reminder 24 hours before each reservation
- Daily summary on the manager home page
- Search, filters and paging in the reservation list
- Audit log showing who changed what and when
- Report of request statuses and reserved, completed and missed device-hours

### Technologies

- C# / .NET 10, ASP.NET Core MVC
- Entity Framework Core and SQL Server LocalDB
- ASP.NET Core Identity
- Google OR-Tools (CP-SAT)
- Bootstrap

### Setup

Requirements: .NET 10 SDK and SQL Server LocalDB.

```powershell
dotnet restore
dotnet tool install --global dotnet-ef --version 10.*
dotnet ef database update --project LabReservationSystem.Web
dotnet run --project LabReservationSystem.Web
```

In Visual Studio, running `Update-Database` in the Package Manager Console does the same.

The connection string is in `LabReservationSystem.Web/appsettings.json`. In development, roles are created at startup. After registering `tester@test.com` and restarting the app, that account gets the Admin role. No password is stored in the code.

### Limitations

- Notifications are not real-time; they appear when the page is opened.
- Purpose-based weekly quotas have a data model but no screen or rule yet.
- No school e-mail verification or institutional login.
- No mobile app or QR check-in.

## Türkçe


Üniversite laboratuvarlarındaki ortak cihazların rezervasyonunu tek yerden yöneten bir web uygulaması. Kullanıcılar uygun saatlere talep açar, laboratuvar sorumlusu talepleri onaylar veya reddeder. Sistem çakışmaları, bakımları ve kapasiteyi sunucu tarafında kontrol eder.

Bilgisayar Mühendisliği Tasarımı dersi kapsamında geliştirildi.

### Roller

- **Öğrenci:** Cihazları görür, rezervasyon talebi açar, kendi rezervasyonlarını ve bildirimlerini takip eder.
- **Öğretim üyesi:** Öğrenci ile aynı işlemleri yapar, ayrıca dersler için haftalık tekrarlanan rezervasyon serisi açar.
- **Laboratuvar sorumlusu:** Talepleri değerlendirir, bina, laboratuvar, cihaz ve bakım kayıtlarını yönetir.
- **Yönetici:** Sorumlunun yaptıklarına ek olarak kullanıcı rollerini, öncelik ayarlarını ve işlem geçmişini yönetir.

Yetki kontrolleri sadece menüde değil, sunucu tarafında da yapılır.

### Özellikler

- Bina, laboratuvar, cihaz grubu ve envanter kodlu fiziksel cihaz yönetimi
- Her cihaz için ayrı çalışma saati, bakım dönemleri ve haftalık kişi başı kullanım sınırı
- Rezervasyon talebi, onay, ret ve iptal
- Onaylanan rezervasyona boştaki fiziksel cihazların otomatik atanması (örneğin `U101-01, U101-03`)
- Cihaz arızalanınca rezervasyonun boştaki başka cihaza geçirilmesi, boş cihaz yoksa iptal edilip kullanıcıya bildirilmesi
- Bina veya laboratuvar kapatılırken etkilenen rezervasyonların gösterilmesi ve onayla iptal edilmesi
- Kapasite dolunca bekleme listesi ve en yakın uygun saat önerisi
- Haftalık tekrarlanan ders serileri
- Kullanım amacı, teslim tarihi ve haftalık kullanıma göre öncelik puanı; gelinmeyen rezervasyon ve son 3 saatte yapılan iptal için puan düşüşü
- İlk gelen alır, öncelik sırası ve OR-Tools yöntemlerini karşılaştıran planlama ekranı
- Gelmedi işareti, öğrencinin mazeret göndermesi ve yöneticinin kararı
- Sistem kaynaklı iptallerde telafi önceliği
- Uygulama içi bildirimler ve rezervasyondan 24 saat önce hatırlatma
- Yönetici ana sayfasında günlük özet
- Rezervasyon listesinde arama, filtreleme ve sayfalama
- Kim neyi ne zaman değiştirdi gösteren işlem geçmişi
- Talep durumları ile rezerve edilen, gerçekleşen ve gelinmeyen cihaz-saat raporu

### Kullanılan Teknolojiler

- C# / .NET 10, ASP.NET Core MVC
- Entity Framework Core ve SQL Server LocalDB
- ASP.NET Core Identity
- Google OR-Tools (CP-SAT)
- Bootstrap

### Kurulum

Gerekenler: .NET 10 SDK ve SQL Server LocalDB.

```powershell
dotnet restore
dotnet tool install --global dotnet-ef --version 10.*
dotnet ef database update --project LabReservationSystem.Web
dotnet run --project LabReservationSystem.Web
```

Visual Studio'da Paket Yöneticisi Konsolu'nda `Update-Database` komutu da aynı işi yapar.

Bağlantı dizesi `LabReservationSystem.Web/appsettings.json` içindedir. Geliştirme ortamında roller uygulama açılırken oluşturulur. `tester@test.com` ile kayıt olunduktan sonra uygulama yeniden başlatılırsa bu hesaba Admin rolü verilir. Parola kodda tutulmaz.

### Eksikler

- Bildirimler anlık gelmez, sayfa açılınca görünür.
- Amaca göre haftalık kontenjanın veri modeli var, ekranı ve kuralı yok.
- Okul e-postası doğrulaması ve kurumsal giriş yok.
- Mobil uygulama ve QR ile giriş yapılmadı.
