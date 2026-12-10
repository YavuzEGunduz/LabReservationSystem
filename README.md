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

## Zaman Kalırsa Yapılacaklar

- Kullanıcılar için mobil uygulama
- QR kod ile cihaz başında giriş ve rezervasyon doğrulama