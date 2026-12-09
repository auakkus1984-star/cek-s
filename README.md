# ÇEKÜS Birim Takip Programı

Toplum Sağlığı Merkezi **Çocuk, Ergen, Kadın ve Üreme Sağlığı (ÇEKÜS)** birimi için masaüstü program.
En fazla **10 personel** aynı anda, ortak bir SQL Server veritabanı üzerinden çalışır. Bütün kullanıcılar **eşit yetkilidir**.

**Ay Yazılım** · Geleceği yazıyoruz

---

## Ekranlar

| Ekran | İşlev |
|---|---|
| **Ana Sayfa** | Takipteki gebe, riskli gebe, bu ay doğum beklenen, lohusa, bebek sayıları; yapılması gereken / yaklaşan / kaçırılan izlem; AP kontrolü gelen; kritik stok. Kartlara tıklayınca ilgili liste açılır. Son günü bu hafta dolan izlemler listesi. |
| **İzlem Takvimi** | Gebe (SAT'a göre), lohusa (doğum tarihine göre), bebek-çocuk-ergen (doğum tarihine göre) izlemlerinden **yapılmamış** olanlar: *süresi içinde* (sarı), *yaklaşan* (mavi), *kaçırıldı* (kırmızı). TDT'yi 14 gün geçen gebeler "doğum bilgisi bekleniyor" olarak çıkar. Çift tıklayınca izlem formu açılır. Excel'e telefonlu **arama listesi** alınır. |
| **Danışanlar** | Bütün kişiler tek listede (T.C. kimlik algoritma kontrolü, mükerrer kayıt kontrolü). Seçilen kişinin bütün geçmişi (gebelik, izlemler, doğum, AP, sevk) alt panelde. Buradan doğrudan gebelik / çocuk izlemi / AP / sevk kaydı açılır. **Kişi kartı** (Excel, yazdırılabilir). **Excel'den toplu aktarma**: elde bulunan gebe/bebek listeleri başlıklarından tanınarak aktarılır (kayıtlı T.C. no'lar atlanır, hatalı satırlar raporlanır); hazır şablon indirilebilir. |
| **Gebe ve Lohusa** | Gebelik kaydı (SAT → TDT ve gebelik haftası otomatik, G-P-A, kan grubu, risk). Gebe izlemi (kaçıncı izlem tarihten önerilir; tansiyon ≥140/90, Hb <11, idrarda protein → "riskli olarak işaretlensin mi?"). Doğum/sonuç girişi ve **bebeği tek tıkla danışan olarak kaydetme**. Lohusa izlemleri. Riskli gebeler kırmızı. |
| **Bebek, Çocuk, Ergen** | İzlem adı protokoldeki gün aralıklarına göre önerilir. Ağırlık (gram yazılırsa kg'a çevrilir), boy, baş çevresi, BKİ, beslenme, kalça / işitme taraması, topuk kanı, D vitamini, demir, gelişim, ergen danışmanlığı. Ağırlık kaybında uyarı. "Sıradaki izlem" sütunu. |
| **Aile Planlaması** | Yeni kabul / devam / yöntem değişikliği / bırakma / danışmanlık. Yönteme göre sonraki kontrol tarihi önerilir. Verilen malzeme **stoktan otomatik düşer**. "Kontrolü gelenler" sekmesi. |
| **Sevk Takibi** | Sevk nedeni, kurum, aciliyet; dönüş tarihi ve sonucu. 14 günden uzun dönüşü beklenen sevkler kırmızı. Gebe izleminde risk, lohusada fazla kanama / depresyon şüphesi, çocukta şüpheli kalça / işitme taraması girilince "sevk kaydı açılsın mı?" diye sorar. Raporlarda bölüme göre sevk sayıları. |
| **Malzeme Stok** | Giriş, sayım düzeltme, diğer çıkış; hareket geçmişi; kritik seviye uyarısı. |
| **Eğitimler** | Grup eğitimleri: konu, hedef grup, yer, kadın/erkek katılımcı, süre, eğitimci. |
| **Toplu Aktarım** | Excel (.xlsx) ve metni seçilebilen PDF'lerden: danışan listesi, gebe listesi (gebelik kaydıyla), gebe izlemleri, bebek-çocuk-ergen izlemleri, aile planlaması kayıtları. Sütunlar başlık adlarından tanınır ("T.C.", "Adı Soyadı", "SAT", "İzlem Tarihi", "Ağırlık"...). Aktarmadan önce önizleme; hatalı satırlar kırmızı ve aktarılmaz; kayıtlı kişi/izlem tekrar eklenmez; işlem tek seferde, hata olursa hiçbir şey yazılmaz. Her tür için Excel şablonu indirilebilir. Taranmış PDF okunmaz. |
| **Raporlar** | Aylık / üç aylık / yıllık: özet göstergeler, AP yöntem dağılımı, malzeme hareket tablosu (dönem başı-giriş-çıkış-dönem sonu), eğitim, mahalleye göre ve personele göre hizmet. **Excel raporu** imza bloklarıyla; istenirse kişi kişi ayrıntı listeleriyle. |
| **DYS (Evrak)** | Bakanlık DYS'ye kısayol: her kullanıcı kendi DYS kullanıcı adını kaydeder, "DYS'yi aç" sayfayı tarayıcıda açar ve kullanıcı adını panoya koyar. **DYS şifresi programda saklanmaz.** Altında her kullanıcının yalnızca kendisinin gördüğü evrak takip listesi (sayı, konu, son tarih; geciken kırmızı). Ana sayfada "Açık DYS evrakım" kartı. DYS adresi Genel Ayarlar → DysAdresi'nden değiştirilebilir. |
| **Tanımlar** | İzlem takvimi (gün aralıkları), AP yöntemleri, malzemeler, eğitim konuları, genel ayarlar, kurum logosu. |
| **Kullanıcılar** | Kayıt onayı, şifre sıfırlama, aktif/pasif. Aktif kullanıcı sayısı 10 ile sınırlı (Genel Ayarlar → AzamiKullanici). |
| **İşlem Geçmişi** | Kim, ne zaman, hangi kaydı ekledi / değiştirdi / sildi. |
| **Yedekleme ve Güncelleme** | Günlük otomatik yedek (son 31 gün + aylık arşiv), geri yükleme, yeni sürümü tek bilgisayardan bütün bilgisayarlara dağıtma. |

### Varsayılan izlem takvimi (Tanımlar'dan değiştirilebilir)

- **Gebe** (SAT'tan itibaren): 1. ilk 14 hafta · 2. 18-24. hafta · 3. 28-32. hafta · 4. 36-38. hafta
- **Lohusa** (doğumdan itibaren): 1-3. ilk 24 saat (hastanede, takip dışı) · 4. 2-5. gün · 5. 13-17. gün · 6. 30-42. gün
- **Bebek**: ilk hafta (1-10. gün), 15. gün (11-29), 41. gün (30-59), 2. ay (60-89), 3. ay (90-115), 4. ay (120-150), 6. ay (180-210), 9. ay (250-290)
- **Çocuk**: 12, 18, 24, 30, 36. ay; 4, 5, 6, 7, 8, 9. yaş — **Ergen**: 10-18 yaş arası her yıl

Kaynak: Sağlık Bakanlığı Doğum Öncesi Bakım ve Doğum Sonu Bakım Yönetim Rehberleri (2018), Bebek-Çocuk-Ergen İzlem Protokolleri (2018). Güncel genelgeyle farklılık varsa Tanımlar → İzlem Takvimi'nden düzeltin.

---

## Kurulum

### 1) Sunucu bilgisayar (bir kez) — otomatik

1. Sürekli açık kalan bilgisayarda `Cekus-Kurulum-x.x.x.exe`'yi çalıştırın, **"Sunucu bilgisayar"** seçin.
2. Veritabanı şifresini belirleyin (en az 8 karakter) ve not alın.
3. Kurulum SQL Server Express'i kurar (bu bilgisayarda zaten `SQLEXPRESS` varsa, ör. Ek Ödeme programı için kurulduysa, onu kullanır), TCP/IP ve Browser'ı açar, güvenlik duvarı izinlerini ekler, `Cekus` veritabanını ve `cekus` kullanıcısını oluşturur.
4. Masaüstüne **Cekus Sunucu Bilgileri.txt** yazılır.

### 2) Kullanıcı bilgisayarları (en fazla 10 kişi)

1. Setup'ta **"Kullanıcı bilgisayarı"** seçin.
2. İlk açılışta bağlantı ekranına: Sunucu `SUNUCUADI\SQLEXPRESS`, veritabanı `Cekus`, "Windows kimlik doğrulaması" işaretsiz, kullanıcı `cekus` + şifre.
3. Program **boş** gelir. İlk açan kişi ad, soyad, T.C. no ve şifresiyle kaydolur. Diğer personel *Kayıt olun* ile kendi hesabını açar; kayıtlı herhangi bir kullanıcı *Kullanıcılar* ekranından onaylar.
4. 5 hatalı şifre denemesinde şifre **12345**'e döner, girişte yenisi istenir.

### 3) İlk ayarlar

- **Tanımlar → Genel Ayarlar**: kurum adı, birim adı, imza blokları.
- **Tanımlar → Malzemeler**: birimin gerçekten takip ettiği AP malzemeleri ve kritik seviyeler; sonra **Malzeme Stok → Malzeme girişi** ile açılış stoğu.
- **Tanımlar → İzlem Takvimi**: gerekirse gün aralıkları.

---

## Kişisel veri (KVKK)

Program sağlık verisi (özel nitelikli kişisel veri) tutar:
- Veriler yalnızca kurum içindeki sunucu bilgisayarın veritabanında durur; internete gönderilmez.
- Her kullanıcı kendi T.C. no + şifresiyle girer; şifreler PBKDF2-SHA256 ile saklanır. Her ekleme / değişiklik / silme kullanıcı adıyla **İşlem Geçmişi**'ne yazılır.
- Ayrıntılı Excel raporu alınırken uyarı verilir; dosyalar yalnızca yetkili kişilerle paylaşılmalıdır.
- Yedek dosyalarını (`.bak`) şifreli bir diskte veya kilitli bir yerde saklayın.

## Geliştirici notları

- C# / WPF, .NET 8, Microsoft.Data.SqlClient, ClosedXML. Altyapı (giriş, bağlantı, sunucu kurulumu, yedekleme, güncelleme, setup) Ek Ödeme Mutemetlik programıyla aynıdır.
- GitHub'a her gönderimde **Actions** kurulum dosyasını üretir (*Actions → son çalışma → Artifacts*). `v1.0.0` gibi bir etiket gönderilirse Releases'a da eklenir.
- Ekran formları `Views/Form.cs` içindeki `FormPenceresi` ile alan listesinden kurulur; yeni alan eklemek için tabloya sütun (Data/Sema.cs, `IF COL_LENGTH ... ALTER TABLE` ile) ve forma bir `Alan` eklemek yeter.
