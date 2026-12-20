# Laboratuvar Cihazları İçin Rol Tabanlı Rezervasyon Sistemi

## Problem Tanımı

Laboratuvar cihazlarının rezervasyon süreçlerinin elle veya dağınık yöntemlerle yönetilmesi; saat çakışmalarına, cihazların verimsiz kullanılmasına ve taleplerin adil biçimde değerlendirilememesine neden olabilmektedir. Bu projede rezervasyon işlemlerini merkezi olarak yöneten, kullanıcı rollerini ve öncelik kurallarını dikkate alan bir sistem geliştirilecektir.

## Projenin Amacı

Kullanıcıların laboratuvar cihazları için rezervasyon talebi oluşturabildiği, laboratuvar sorumlularının talepleri onaylayıp reddedebildiği ve yöneticilerin sistemi yönetebildiği bir web uygulaması geliştirmek amaçlanmaktadır. Sistem; çakışmaları engelleyecek, dolu saatlerde en yakın uygun zamanı önerecek ve cihaz kullanımının daha verimli ve adil olmasını sağlayacaktır.

## Kullanıcı Rolleri

- Öğrenci
- Öğretim üyesi
- Laboratuvar sorumlusu
- Sistem yöneticisi

Her kullanıcı yalnızca rolüne ait işlemlere erişebilecektir. Öğretim üyeleri araştırma amacıyla normal rezervasyon oluşturabilecek ve dersler için haftalık tekrarlanan rezervasyon tanımlayabilecektir.

## Temel Özellikler

- Kullanıcı kaydı, giriş işlemleri ve rol tabanlı yetkilendirme
- Laboratuvar ve cihaz bilgilerinin yönetilmesi
- Cihaz kapasitesi ve bakım saatlerinin tanımlanması
- Rezervasyon talebi oluşturma
- Rezervasyonları onaylama veya reddetme
- Saat çakışmalarını engelleme
- Dolu saatlerde en yakın uygun zamanı önerme
- Bekleme listesi oluşturma
- Haftalık tekrarlanan ders rezervasyonları
- Kişi başına kullanım kotası ve amaca göre kontenjan
- Anlık uygulama içi bildirimler
- Cihaz kullanım ve rezervasyon raporları

## Önceliklendirme Kuralları

Her rezervasyon talebi için aşağıdaki ölçütlerden bir öncelik puanı hesaplanacaktır:

- Tez ve bitirme çalışmaları, ders projeleri ve kişisel çalışmalara göre daha yüksek öncelik alacaktır.
- Teslim tarihi yakın olan taleplerin önceliği artırılacaktır.
- İlgili hafta cihazı daha az kullanan kullanıcıya öncelik verilecektir.
- Rezervasyonuna gelmeyen kullanıcının önceliği belirli bir süre düşürülecektir.
- Puanların eşit olması durumunda önce başvuran kullanıcıya öncelik verilecektir.
- Kuralların ağırlıkları sistem yöneticisi tarafından değiştirilebilecektir.

## Optimizasyon ve Değerlendirme

Rezervasyon taleplerinin toplu olarak yerleştirilmesi için OR-Tools kullanılacaktır. Optimizasyon yöntemi; ilk gelen alır ve basit öncelik sıralaması yöntemleriyle karşılaştırılacaktır. Yöntemler cihaz doluluk oranı, karşılanan talep oranı ve adalet ölçütleri üzerinden değerlendirilecektir.

## Kullanılacak Teknolojiler

- ASP.NET Core MVC
- Entity Framework Core
- SQL Server
- ASP.NET Core Identity
- SignalR
- OR-Tools .NET
- Bootstrap
- Git ve GitHub

## Kurulum ve Çalıştırma

Gereksinimler:

- .NET 10 SDK
- SQL Server LocalDB (veya bağlantı dizesinde tanımlanmış bir SQL Server örneği)

Projeyi yerel ortamda hazırlamak için depo kökünde aşağıdaki komutlar çalıştırılır:

```powershell
dotnet restore
dotnet tool install --global dotnet-ef --version 10.*
dotnet ef database update --project LabReservationSystem.Web
dotnet run --project LabReservationSystem.Web
```

Visual Studio kullanılıyorsa veritabanı güncellemesi, Paket Yöneticisi Konsolu'nda varsayılan proje `LabReservationSystem.Web` seçilerek `Update-Database` komutuyla da uygulanabilir.

Uygulamanın kullandığı bağlantı dizesi `LabReservationSystem.Web/appsettings.json` dosyasındaki `DefaultConnection` alanında bulunur. Geliştirme ortamında roller uygulama başlarken otomatik oluşturulur. `tester@test.com` kullanıcısı daha önce kayıtlıysa geliştirme ortamında Admin rolü atanır; parola kaynak kodda tutulmaz.

## Temel Kullanım Akışı

1. Kullanıcı kayıt olur ve sisteme giriş yapar.
2. Öğrenci veya öğretim üyesi cihaz listesinden uygun saatleri görüntüler ve rezervasyon talebi oluşturur.
3. Laboratuvar sorumlusu ya da yönetici talepleri inceler; onaylar, reddeder veya planlama ekranındaki yöntemleri karşılaştırır.
4. Sistem kapasiteyi, bakım dönemlerini ve kullanıcının başka cihazlardaki saat çakışmalarını denetler.
5. Onaylanan rezervasyon kullanım sonrasında tamamlandı veya gelmedi olarak sonuçlandırılır.

## Doğrulama

Teslimden önce en az aşağıdaki komut çalıştırılmalıdır:

```powershell
dotnet build LabReservationSystem.Web.slnx --no-restore
```

Manuel kontrolde kayıt/giriş, rol bazlı menü, rezervasyon oluşturma, kapasite ve kullanıcı çakışması, bakım dönemi, onay/red/iptal, geçmiş rezervasyon görünümü, bildirimler, ders serileri, bekleme listesi, planlama ve rapor ekranları sınanmalıdır.

## Zaman Kalırsa Yapılacaklar

- Kullanıcılar için mobil uygulama
- QR kod ile cihaz başında giriş ve rezervasyon doğrulama
