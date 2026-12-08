# CLAUDE.md — ApartmanAidatTakip (Apartman/Site Aidat Takip Sistemi)

Bu dosya projenin mimarisini, veri tabanı yapısını, iş akışını ve dosya tasarımını tek yerde toplar. Amaç: aynı yerlere tekrar tekrar bakmadan geliştirmeye devam edebilmek. Tüm domain terimleri **Türkçe**'dir.

> Geliştirici: Buğra Öztürk · Dil: Türkçe UI · Model: ASP.NET MVC 5 (.NET Framework 4.7.2)

---

## 1. Teknoloji Yığını

| Katman | Teknoloji |
|--------|-----------|
| Framework | ASP.NET MVC 5 (`Microsoft.AspNet.Mvc` 5.2.7), Razor (.cshtml) |
| Veri erişimi | Entity Framework 6 **Database First** — model `Models/Model1.edmx`'ten (T4 `.tt`) üretilir |
| Veri tabanı | Microsoft SQL Server. Connection string adı `AptVTEntities`; yerel: `data source=BUGRA;initial catalog=aptmhs25122025` |
| PDF | iTextSharp 5 |
| Excel | ClosedXML + EPPlus |
| Frontend | Bootstrap, jQuery 3.4.1, NiceAdmin teması (`Content/Admin/assets`: apexcharts, echarts, quill, tinymce, simple-datatables, boxicons, remixicon) |

### Kritik kurallar
- **Git Commit Yasaktır:** Bu projede hiçbir zaman `git commit` veya otomatik commit komutu atılmamalıdır.
- **`.csproj` Kaydı:** Yeni bir sayfa, component veya kod dosyası oluşturulduğunda/eklendiğinde, bu dosya mutlaka `ApartmanAidatTakip/ApartmanAidatTakip.csproj` dosyasına (örn. `<Content Include="..." />` veya `<Compile Include="..." />`) kaydedilmelidir. Aksi halde `publish` (yayınlama) aşamasında projeye dahil edilmemektedir.
- **Üretilen dosyaları elle düzenleme:** `Model1.Context.cs`, `Model1.Designer.cs`, `Model1.cs`. Değişiklik gerekiyorsa EDMX'ten yeniden üret.
- **Yeni `.cs` / `.cshtml` dosyaları UTF-8 (BOM'lu) kaydedilmeli**, yoksa Türkçe karakterler bozulur.
- **Mevcut açık (light) tasarım hiç bozulmadan** korunur; dark mode ayrı katman olarak eklenmiştir.
- Yalnızca `Content/Admin/assets` okunur; `Content/Admin` altındaki boş şablon HTML dosyaları atlanır.
- Her controller kendi `AptVTEntities db = new AptVTEntities();` alanını açar (DI yok).

---

## 2. Proje Düzeni

```
ApartmanAidatTakip.sln
└── ApartmanAidatTakip/
    ├── App_Start/        RouteConfig (default controller = AnaSayfa/Index), BundleConfig, FilterConfig
    ├── Controllers/      İş mantığı (aşağıda)
    ├── Models/           EF entity'leri + DB view entity'leri (*View) + Model1.edmx
    ├── Views/            Admin/ AnaSayfa/ Ayarlar/ Daire/ Makbuz/ Raporlar/ TopluMakbuz/ Shared/
    ├── Scripts/ Content/  İstemci varlıkları
    └── Web.config        Connection string + ayarlar
```

Shared layout'lar: `_Layout`, `_AdminLayout`, `_DaireLayout`.

---

## 3. Veri Tabanı Yapısı

EF Database First. Aşağıdaki tablolar `Models/*.cs` entity'lerinden birebir çıkarılmıştır. Neredeyse tüm tablolar `BinaID` ile bir binaya (tenant) bağlıdır — **tüm sorgular giriş yapılan binaya göre filtrelenir**.

### 3.1 Ana tablolar

**Binalar** — bina/site kaydı (tenant kökü)
| Kolon | Tip | Not |
|-------|-----|-----|
| BinaID | int PK | |
| BinaAdi, Adres, VergiNo | string | |
| DaireSayisi, DukkanSayisi | int? | daire ve dükkan kotası |
| Durum | string | soft-delete / aktiflik |
| SozlesmeBaslamaTarihi, SozlesmeBitisTarihi | datetime? | lisans/sözleşme süresi |
| BinaKullaniciAdi | string | |
| MakbuzOnayKaldir, YoneticiAidatEkleme | bool? | Ayarlar bit bayrakları |

**Daireler** — daire/kullanım birimi
| Kolon | Tip | Not |
|-------|-----|-----|
| DaireID | int PK | |
| DaireNo, BinaID | int? | |
| AdSoyad, Telefon, TC | string | asıl sakin |
| DaireDurum, YonetimdeMi, Aciklama | string | |
| DukkanMi | bool | `true` ise dükkan (`1001+` no ile eklenir) |
| GirisKodu | string | 4 haneli daire giriş PIN kodu |
| Borc | decimal? | güncel bakiye borç (`borcduzenle` ile hesaplanır) |

**Kullanicilar** — yönetici/panel kullanıcıları
| Kolon | Tip | Not |
|-------|-----|-----|
| KullaniciID | int PK · BinaID int? | |
| KullaniciAdi, AdSoyad, Parola, Telefon | string | Parola MD5 hash |
| Yetki | string | `"1"` = admin/superadmin |
| Durum | string | |

### 3.2 Aidat / Ek / Dönem

**Aidat** — dönemsel aidat borcu: `AidatID PK`, `AidatAy` (string), `AidatYil` (int?), `AidatTutar` (decimal?), `DaireNo`, `BinaID`, `Durum`, `ZamEklendiMi` (gecikme zammı işlendi mi).

**Ek** — daireye ek/ekstra ücret: `EkID PK`, `EkAy`, `EkYil`, `EkTutar`, `DaireNo`, `BinaID`, `Durum`.

**AidatTanim** — bina bazlı **aylık aidat tanımı** ("bu ay aidat bu kadar"): `ID PK`, `BinaID`, `AidatYil` (int), `AidatAy` (**int 1–12**, Aidat'taki gibi string değil), `Tutar` (decimal 18,2). `(BinaID, AidatYil, AidatAy)` tekil indeksli. EDMX'e elle eklendi; entity `Models/AidatTanim.cs`, DbSet `AidatTanims`, script `AidatTanim_tablo.sql`. **Başlangıç:** `VeriBaslangic.AidatTanimHazirla()` tablo yoksa oluşturur, **boşsa** geçmiş `Aidat` kayıtlarından her bina+yıl+ay için **en sık tutarı (mod; eşitlikte büyük)** aktarır — `Durum` A/P, yalnızca düz ay adları (`"Ekim - 2"` partileri hariç). Doluysa dokunmaz.

**Kasa** — bina bazlı aylık dönem/kasa satırı: `KasaID PK`, `KasaAy`, `KasaYil`, `KasaAidat`, `KasaEk`, `KasaToplam`, `BinaID`, `AyKodu`. Bir dönemin açılıp açılmadığı bu tablodan `DonemEklendiMi()` ile kontrol edilir.

**AcilisBakiye** — bina açılış bakiyesi: `AcilisBakiyeID PK`, `BinaID`, `EkTutar`, `AidatTutar`, `ToplamTutar`.

**PesinOdemeler** — daire bazlı peşin **yıl** ödemesi: `ID PK`, `DaireID`, `Yil`, `BinaID`. Bir dairenin tüm yılı peşin ödediği durum; dönem eklenirken o daireye o yıl hiç aidat eklenmez (atlanır).

**AylikPesinOdemeler** — daire bazlı peşin **ay** ödemesi: `ID PK`, `DaireID`, `Yil`, `Ay` (1–12), `BinaID`. Seçili ayları peşin ödeme; **her ödenen ay için bir satır**. EDMX'e elle eklendi (SSDL+CSDL+mapping); entity `Models/AylikPesinOdemeler.cs`, DbSet `AylikPesinOdemelers`, tablo `AylikPesinOdemeler_tablo.sql`. Ekrana taşırken daire+yıl bazında gruplayan salt-okunur DTO `Models/AylikPesinOdemeListe.cs` kullanılır (DB view değil). **Yıllık peşinden farkı:** dönem eklenirken o aylara aidat **yine eklenir** (ama borç artmaz) ve karşılığında anında ödenmiş/onaylı makbuz kesilir.

### 3.3 Tahsilat / Gider / Makbuz

**Makbuz** — makbuz başlığı: `MakbuzID PK`, `MakbuzNo`, `BinaID`, `DaireID`, `MabuzTutar` (dikkat: kolon adı yazım olarak "Mabuz"), `MakbuzTarihi`, `Aciklama`, `Durum`, `OnayliMi` (bool?).

**MakbuzSatir** — makbuz satırı (aidat/ek kalemleri): `MakbuzSatirID PK`, `MakbuzID` (FK), `AyAdi`, `YilAdi`, `Tutar`, `DaireID`, `BinaID`, `Durum`, `EkMiAidatMi` (satırın Ek mi Aidat mı olduğunu ayırır).

**Tahsilat** — genel tahsilat/gelir kaydı: `TahsilatID PK`, `TahsilatAciklama`, `TahsilatTutar`, `TahsilatTarih`, `BinaID`, `Durum`, `TahsilatNo`, `DemirbasMi` (bool?).

**Gider** — gider kaydı: `GiderID PK`, `GiderAciklama`, `GiderTuruID` (FK), `GiderTutar`, `GiderTarih`, `BinaID`, `Durum`, `GiderNo`.

**GiderTuru** — gider tipi sözlüğü: `GiderTuruID PK`, `GiderTuruAdi`, `BinaID`. **Sabit ID bağımlılığı:** kodun çoğu yeri `GiderTuruID` 1–10'u hard-code kullanır (1=Elektrik, 2=Su, 3=Bakım Onarım, 4=Maaş, 5=SSK, **6=Demirbaş**, 7=Yönetim, 8=Temizlik, 9=Diğer, 10=Yakıt-Isınma; ör. DetayliGelirGider, AidatHesaplama). Sorgular BinaID'ye göre **filtrelenmez** (global, BinaID=0). **Başlangıç seed'i:** uygulama ilk çalıştığında `Helpers/VeriBaslangic.Calistir()` (Global.asax `Application_Start`'tan çağrılır) tablo **yoksa oluşturur**, tablo **boşsa** bu 10 türü sabit ID'lerle (`SET IDENTITY_INSERT`) ekler; tabloda veri varsa dokunmaz (her açılışta tekrar çalışmaz, DB erişilemezse sessizce atlar).

**SabitGider** — sabit (her ay tekrar eden) gider şablonu: `SabitGiderID PK`, `GiderAciklama` (nvarchar 500), `GiderTuruID`, `GiderTutar` (decimal 18,2), `BinaID`, `Durum` (`A`/`P` soft-delete), `SonOdemeGunu` (int? 1-31). DB'ye yazılır; bir **şablondur**, gerçek gider değildir — `SabitGiderOlustur` / `SabitGiderOde` ile `Gider` kaydına kopyalanır. EDMX'e elle eklendi (SSDL+CSDL+mapping); entity `Models/SabitGider.cs`, DbSet `SabitGiders`. Ekrana taşırken tür adıyla join'li, bu ayki ödeme ve vade hesaplarını taşıyan salt-okunur DTO `Models/SabitGiderListe.cs` kullanılır (DB view değil).

### 3.4 Yardımcı tablolar
- **Hareketler** — denetim/işlem günlüğü: `HareketID PK`, `BinaID`, `KullaniciID`, `OlayAciklama`, `Tarih`, `Tur`.
- **Duyurular** — duyurular: `ID PK`, `Baslik`, `Aciklama`, `Tarih`, `Durum`.
- **Notlar** — bina notları: `ID PK`, `Aciklama`, `BinaID`, `BorcAciklama`.
- **DigerDaireSakinleri** — bir dairenin ek sakinleri: `ID PK`, `DaireID`, `AdSoyad`, `Telefon`, `DaireDurum`, `TC`.
- **KullaniciBinalar** — çoklu bina yetki ara tablosu (`N:N`, `CokluBina_Kurulum.sql`): `KullaniciBinaID PK`, `KullaniciID`, `BinaID`, `VarsayilanMi` (bool), `Durum` (`A`/`P`), `KayitTarihi`.
- **DaireSakinGecmisi** — daire sakin/kiracı değişim arşivi (`CokluBina_Kurulum.sql`): `ID PK`, `DaireID`, `AdSoyad`, `Telefon`, `BaslangicTarihi`, `BitisTarihi` (nullable), `Durum` (`A`/`P`).

### 3.5 Read-only DB View'ları (`*View` entity'leri)
Liste ve rapor ekranlarını besleyen, SQL view'larına eşlenmiş salt-okunur entity'ler:
`AidatView`, `EkView`, `GiderView`, `HareketView`, `KasaView`, `MakbuzView`, `MakbuzSatirView`, `KullanicilarView`, `TahsilatView`, `PesinOdemelerView`.
Bunlara yazılmaz; join'li/özet verileri hazır sunarlar (ör. `KullanicilarView` giriş doğrulamasında kullanılır).

### 3.6 Numara sıralama (belge no) mantığı
`MakbuzNo`, `GiderNo`, `TahsilatNo` uygulama tarafından yönetilir; silme/ekleme sonrası `MakbuzNoDuzenle()` / `GiderNoDuzenle()` / `TahsilatNoDuzenle()` ile yeniden sıralanır.

---

## 4. Controller'lar ve Sorumluluklar

| Controller | Rol |
|-----------|-----|
| **AnaSayfa** (~3000 satır) | Ana yönetici uygulaması: aidat (DaireBorclandir, **TopluGecmisBorclandir**, DonemEkle, **DonemIptal**, AidatDuzenle/Sil, **AidatTopluSil**), ekler (Ek*, **EkTopluSil**), giderler (Giderler, GiderEkle/Guncelle/Sil, GiderMakbuz), sabit giderler (SabitGiderEkle/Guncelle/Sil, SabitGiderOlustur, **SabitGiderOde**), tahsilatlar (Tahsilat*), sakinler (Sakinler, SakinEkle, SakinEkleExcel, SakinDuzenle, EkSakinEkle/Sil), açılış bakiyesi, notlar, peşin ödemeler, borçlu daireler (+PDF/Excel), daire sorgu (DaireSorgu), **daire ödeme durumu takvimi (DaireOdemeDurumu)**, **aidat hesaplama / tahmini aidat (AidatHesaplama)**, **aylık aidat tanımı (AidatTanimlama/AidatTanimKaydet)**, gecikme zammı (GecikmeZammı) |
| **Admin** | Superadmin paneli: Binalar ve Kullanicilar yönetimi, soft-delete + geri alma (BinaSil/BinaGeriAl/BinaTamamenSil, Kullanici eşdeğerleri), Duyurular, binalar arası Hareketler, şifre değişimi. Google Authenticator + rate limit + şifre sıfırlama içerir |
| **Makbuz** | Tek makbuz yaşam döngüsü: Olustur/Ekle, satır ekleme (AidatSatirEkle, EkSatirEkle), SatirCikar, MakbuzSil, GeneratePdf, Ara |
| **TopluMakbuz** | Bir daire için seçili aidat/eklerden toplu makbuz üretimi |
| **Raporlar** | Her raporun ekran + `*PDF` aksiyonu: GelirGider, DetayliGelirGider, DenetciRaporu, TureGoreGiderler, **YillikTureGoreGiderler**, DevirBakiyeleri, TureGoreGelirGiderTarihBazli, EnSadikOdeyenler, **FinansalRiskAnalizi** |
| **Daire** | Sakin (kiracı) tarafı: `Telefon + DaireNo + 4 haneli PIN` ile giriş (`?bina=` opsiyonel, çoklu eşleşmede `BinaSec`), mobil-first `Index` (ödenen dönem rozetleri, arama/dönem/tarih filtresi, sayfalandırma), HTML makbuz (`MakbuzGor`), PDF makbuz (`Makbuz`), self-servis `PinDegistir`/`PinGuncelle` |
| **Ayarlar** | Bina ayarları: `AyarlariGuncelle` `Binalar` üzerindeki bit bayraklarını (MakbuzOnayKaldir, YoneticiAidatEkleme) JSON ile açar/kapatır; yönetici Google Authenticator 2FA yönetimi (`IkiAdimAktiflestir`, `IkiAdimYedekYenile`, `IkiAdimKapat`); `VeriYedekle` (aktif binaya ait tüm verileri 12 sekmeli `.xlsx` olarak indirir) |
| **MobilApi** | Tek `[HttpPost] GetBorcluDaireler` JSON ucu; auth = **sabit paylaşılan şifre** (`bugraozturk1905`), cookie/session değil |

---

## 5. Kimlik Doğrulama Modeli (ÜÇ ayrı şema)

1. **Yönetici uygulaması** (AnaSayfa, Ayarlar, Makbuz, Raporlar, TopluMakbuz) — **imzalı cookie + sunucu yetki doğrulamalı**.
   `AnaSayfa.Login`, yalnızca `KullaniciAdi + Parola` ile aktif kullanıcıyı doğrular (`Yetki != "1"`, MD5 hash), `KullaniciBinalar` üzerinden yetkili + sözleşmesi aktif binaları çeker: 1 binası varsa direkt `AnaSayfa/Index`, >1 binası varsa `BinaSec` ekranına yönlendirir; içeride üst menüden `BinaDegistir` ile bina değiştirilebilir. `KullaniciBilgileri` çerezi `HttpOnly = true` ve `CookieSecurityHelper.ImzaOlustur` (`MachineKey.Protect`) imzalıdır (`Sig`). `FilterConfig`'de kayıtlı `Filters/BinaYetkiFilter` her istekte imzayı ve `KullaniciBinalar` yetkisini doğrular; manipülasyonda çerezi temizleyip `/AnaSayfa/Login`'e atar ve `_Layout` için `ViewBag.YetkiliBinalar`'ı doldurur. `LoginRateLimiter` + Google Authenticator 2FA (`LoginDogrula` / `Ayarlar` 2FA aksiyonları) + `SifremiUnuttum`/`SifreYenile` destekli.
2. **Daire paneli** (DaireController) — **Session tabanlı**. `Daire.Login`, `TelefonHelper.Normalize10Hane` (10 hane) + `DaireNo` + 4 haneli `GirisKodu` (PIN) ile doğrular; `LoginRateLimiter` korumalıdır. Opsiyonel `?bina=BinaKullaniciAdi` destekler; aynı telefon+daire no+PIN birden fazla binada eşleşirse `Daire/BinaSec` gösterir.
3. **Admin paneli** (AdminController) — **Session tabanlı**. `Admin.Login`, `Kullanicilar`'ı `Yetki=="1"` ile kontrol eder ve `Session["AdminID"]` / `Session["KullaniciAdi"]` atar. Google Authenticator 2FA + rate limit destekli.
4. **MobilApi** — sabit şifre (yukarıda).

> Güvenlik notu (mevcut durum, istenmedikçe "düzeltilmez"): parolalar MD5; mobil API sabit şifre; `KullaniciBilgileri` çerezi `MachineKey.Protect` imzalıdır (`Sig`).

### 5.1 Çoklu Bina, Dükkan, Sakin Geçmişi ve Veri Yedekleme (`coklu-bina-yapisi`)
- **Admin çoklu bina & benzersiz kullanıcı adı:** `AdminController.KullaniciAdiKontrol` + `KullaniciEkle` / `KullaniciDuzenle` benzersiz `KullaniciAdi` zorunlu kılar (buton pasifleşir), Select2 çoklu bina (`BinaIDler`) ile `KullaniciBinalar` senkronize edilir. Telefonlar `05XX XXX XX XX` maskelenip `TelefonHelper.Normalize10Hane` ile 10 hane kaydedilir.
- **Dükkan ayrımı (`DukkanMi` / `DukkanSayisi`):** `AnaSayfa/Sakinler` (`/AnaSayfa/Sakinler?tip=dukkan` ile Dükkan Sakinleri) ve `Dükkan Borçlandır` (`/AnaSayfa/TopluGecmisBorclandir?tip=dukkan`) ayrıdır; dükkan numaraları `1001+` başlar ve `Binalar.DukkanSayisi` ile sınırlıdır. `DonemEkle` yalnızca normal dairelere (`!DukkanMi`) dönem açar. `TopluGecmisBorclandir` dükkan sayfasında yalnızca dükkanlar arasında, ayrıca `Aidat` ve `Ek` için birbirinden bağımsız (`SiraliAyEtiketiBul`) mükerrer dönem kontrolü yapar.
- **Sakin / Kiracı değişimi & Makbuz arşivi:** `AnaSayfa/SakinDuzenle` formundaki *"Yeni sakin / kiracı geldi"* anahtarı işaretlenirse eski sakin `DaireSakinGecmisi`'ne kapatılır, yeni kayıt açılır ve dairenin 4 haneli `GirisKodu` yenilenir (işaretlenmezse normal düzeltme sayılır). `Daire` panelinde aktif sakin varsa yalnızca `MakbuzTarihi >= BaslangicTarihi` makbuzlar görünür (URL'den eski `MakbuzID` erişimi engellenir). `MakbuzController` PDF çıktısında `MakbuzTarihi`'ne denk gelen `DaireSakinGecmisi` dönemindeki sakinin adını basar.
- **Bina Veri Yedekleme (`Ayarlar/VeriYedekle`):** `ClosedXML` ile aktif `BinaID`'ye ait 12 sayfalı `.xlsx` (Bina, Daire/Dükkan, Sakin Geçmişi, Kasalar, Aidatlar, Demirbaş-Ekler, Giderler, Tahsilatlar, Makbuzlar, Makbuz Satırları, Peşin Ödemeler, Açılış Bakiyesi) indirir.

---

## 6. Ortak Yardımcı Metotlar (her controller'da KOPYALANMIŞ)

Bunlar merkezi değildir — ihtiyaç duyan her controller'a kopyalanmıştır. **Birini değiştirirken kardeşlerinin de aynı düzeltmeye ihtiyacı var mı diye bak.**

- `Sabit()` — ortak ViewBag verisi (kalan lisans günü `KalanGun`/`Percent`, aktif `Duyurular`) cookie'deki BinaID'den; çoğu GET aksiyonunun başında çağrılır.
- `DonemEklendiMi()` — geçerli ayın döneminin (BinaID+yıl+ay için Kasa satırı) var olup olmadığını kontrol eder; `ViewBag.DonemSorgu` atar.
- `MakbuzNoDuzenle()` / `GiderNoDuzenle()` / `TahsilatNoDuzenle()` — belge numaralarını yeniden sıralar.
- `borcduzenle(int DaireID)` — makbuz/aidat değişimi sonrası dairenin `Borc` değerini yeniden hesaplar (`Durum=="A"` aidat + ek toplamı).
- `bosmakbuzsil()` — boş makbuzları siler.
- `DonemKasaOlustur(yil, ay, BinaID, acilis)` (AnaSayfa'ya özel, private) — verilen ay/yıl için devir bakiyesini (önceki ay kasası/açılış bakiyesi + önceki ayın tahsilat/makbuz gelirleri − giderleri) hesaplayıp o aya ait `Kasa` satırını oluşturur. `DonemEkle`'nin çok-aylı backfill'inde her ay için çağrılır; devir zinciri için kendi içinde `SaveChanges` yapar.

---

## 7. Temel İş Akışları

**Dönem açma (aylık):** Yönetici `DonemEkle` ile ilgili ay/yıl için `Kasa` satırı oluşturur → `DaireBorclandir` her daireye o dönemin `Aidat` (ve varsa `Ek`) kaydını yazar → `Daireler.Borc` güncellenir.

- **Aidat tutarı önerisi (DonemEkle GET):** Önce `AidatTanim`'da **içinde bulunulan ay** için tanım varsa o tutar basılır (`ViewBag.OneriKaynak="tanim"`); yoksa en son açılan dönemin aidat kayıtlarından **en sık tekrar eden tutar (mod)** öneri olarak basılır (`ViewBag.OnerilenAidat`, `OneriKaynak="mod"`) — tek bir düşük daire tutarının yanlış referans olmasını önler. View'de kutuya yazıldıkça **binlik ayracı nokta** uygulanır (`formatThousands`); submit öncesi noktalar temizlenip (`stripSeparators`) sunucuya ham tam sayı gider. **Demirbaş/Ek kutusuna öneri yapılmaz**, boş kalır (değişken ve zorunlu olmayan alan).
- **Atlanan ara ayları doldurma (DonemEkle POST):** Hedef ay yine içinde bulunulan ay olmalıdır; ancak en son `Kasa` dönemi ile hedef ay arasında atlanan aylar varsa (ör. son=Mayıs, hedef=Ekim → Haziran…Ekim) **tüm eksik aylar** sırayla borçlandırılır. Her ay için `DonemKasaOlustur` ile Kasa (devir) oluşturulur ve daireler borçlandırılır: **ara aylar `AidatTanim`'daki kendi tutarıyla** (tanım yoksa girilen tutar), **hedef ay her zaman girilen tutarla**. Kullanılan tutar her ay için `AidatTanim`'a yazılır (yoksa eklenir, farklıysa güncellenir). Peşin ödeyen + yönetici muafiyeti her ay için geçerli; peşin ödeme yıl bazlıdır. **Ek/Demirbaş yalnızca hedef aya** eklenir, ara aylara eklenmez. Tüm işlem tek transaction; aidat/borç toplu tek `SaveChanges`.

**Aylık peşin ödeme (ay bazlı):** `PesinOdemeler` ekranında yıllık peşinin altında ayrı bir **"Aylık Peşin Ödemeler"** bölümü vardır. Yönetici bir daire için o yılın **seçili aylarını** peşin işaretler (`AylikPesinOdemeEkle`; her ay için bir `AylikPesinOdemeler` satırı). Kayıt **düzenlenebilir** (`AylikPesinOdemeGuncelle` — eski satırları silip yeni seçimi yazar) ve silinebilir (`AylikPesinOdemeSil`). View'de ay seçimi ızgara checkbox'larla yapılır; seçilen aylar **ardışık değilse** (arada ay atlanmışsa) SweetAlert ile uyarı verip çift onay ister (`aylikSubmitKontrol`). `DonemEkle` o aya geldiğinde: yıllık peşinli daire atlanır (aidat yok); **aylık** peşinli daire için aidat **`Durum="P"` olarak yine eklenir** (borç artmaz), o dairenin tüm peşin ayları **tek makbuzda** (`OnayliMi=true`, `MakbuzTarihi=bugün`, `EkMiAidatMi="A"`) toplanır. Aylık peşinli daireler döngüde **önce** işlenir; makbuz satırları döngü dışında tek `SaveChanges` ile yazılıp `MakbuzNoDuzenle` çağrılır.

**Dönem iptali (son dönemi sıfırlama — `DonemIptal`):** Yanlış tutarla açılan **yalnızca en son açılan dönemi** (Kasa'daki en büyük yıl+ay) geri alır; daha eski aylar iptal edilemez. **Güvenlik:** yöneticinin parolası (`Crypto.Hash(…,"MD5")` ile karşılaştırılır) + 2FA açıksa Google Authenticator kodu (`TwoFactorHelper.ValidateCode`) zorunlu; doğrulama başarısızsa hiçbir şey silinmez. Tek transaction içinde o ay/yıla ait **Makbuz + MakbuzSatir, Gider, Tahsilat, Aidat, Ek ve Kasa** kayıtları silinir, `MakbuzNoDuzenle`/`GiderNoDuzenle`/`TahsilatNoDuzenle` ile belge noları yeniden sıralanır, tüm daire borçları yeniden hesaplanır, `Hareketler`'e log yazılır. **Kritik:** Makbuz satırları silinmeden önce, iptal edilen dönem **dışındaki** bir aidat/ek'i kapatan satırların ilgili `Aidat`/`Ek` kaydı tekrar `Durum="A"` yapılır (geçmiş dönem ödemesinin borç yeniden hesapta geri doğması için) — iptal edilen dönemin kendi aidat/ek'i zaten tamamen silindiği için ona dokunulmaz. View'de SweetAlert ile çift onay; form `onsubmit="return false"` ile Enter'a basınca onaysız/spam gönderim engellenir (programatik `form.submit()` çalışmaya devam eder).

**Toplu geçmişe dönük borçlandırma (`TopluGecmisBorclandir`):** Ayrı bir ekranda seçilen **ay/yıl** için birden çok daireyi tek seferde borçlandırır — bireysel `DaireBorclandir` gibi **Kasa/dönem oluşturmaz**, sadece daire bazlı `Aidat`/`Ek` + `Daireler.Borc` yazar. Her dairenin yanında checkbox + ayrı **tutar** + ayrı **tür (Aidat/Demirbaş)** vardır; üstteki **"Toplu Doldur"** kutusu seçili tüm satırlara tutar+tür basar (sonradan tek tek değiştirilebilir). View'de **shift ile aralık seçme** desteklenir. Yalnızca işaretli ve tutarı >0 olan satırlar işlenir. **Geçmiş serbest, gelecek ay engellidir** (amaç geçmişe dönük/atlanan ayları doldurmak). POST parallel array ile gelir (`int[] DaireNolar, string[] Tutarlar, string[] Turler`, `string AidatAy, int AidatYil`); tek transaction + döngü dışında **tek `SaveChanges`**. **Mükerrer yönetimi (sıralı ek numara):** o ay/yıl için (ödenmiş/ödenmemiş fark etmez) daha önce **herhangi** bir `Aidat`/`Ek` kaydı varsa, iki ayrı "Mayıs 2026" karışmasın diye bütün parti tek tip olacak şekilde ay adına sıralı numara eklenir (düz `"Mayıs"`=1 sayılır → `"Mayıs - 2"`, tekrar `"Mayıs - 3"`). Hiç kayıt yoksa düz ay adı kullanılır. Numara aidat+ek için **ortak** hesaplanır (tek tiplik). Menü: **Yönetim İşlemleri → Toplu Geçmiş Borçlandır**.

**Toplu aidat/ek silme (`AidatTopluSil` / `EkTopluSil`):** `EklenenAidatlar` ve `EklenenEkler` listelerinde sol checkbox ile seçili kayıtları toplu soft-delete eder (`Durum="S"`). **Makbuzu olan kayıtlar atlanır** (makbuz satırları `AyAdi|YilAdi|DaireID` anahtarıyla tek sorguda `HashSet`'e çekilir, döngü içinde sorgu yok). Etkilenen dairelerin borcu yeniden hesaplanır; tek transaction + toplu `SaveChanges` + `Hareketler` log. POST `int[] ids` alır. Sonuç mesajı "X silindi (Y makbuzlu atlandı)" biçimindedir.

**İstemci tarafı liste deseni (EklenenAidatlar / EklenenEkler / Sakinler):** Bu üç listede tema `.datatable` (simple-datatables) **kullanılmaz** — çünkü sayfa dışı satırları DOM'dan kaldırıp toplu seçimi bozar. Yerine view içinde kendi hafif **arama + sayfalama + (gerekli yerde) checkbox seçimi** JS'i kuruludur: tüm satırlar DOM'da kalır, sadece `display:none` ile gizlenir (böylece farklı sayfalardaki seçimler bile silme formuna dahil olur). Arama satır `data-search` attribute'una göre yapılır; `.row-check` tıklamalarında **shift ile aralık seçme** vardır; sayfa başına seçimi + "« 1 2 3 »" sayfalama + "X-Y / toplam" bilgisi bulunur. **Sakinler:** sadece arama+sayfalama (checkbox yok), arama **yalnızca daire no + ad soyad + Ev Sahibi/Kiracı** üzerinden (telefon/TC/borç hariç), sayfa başına 10/20/30/40/50 (varsayılan 10). **EklenenAidatlar/EklenenEkler:** checkbox + toplu sil dahil, sayfa başına 25/50/100/250/Tümü (varsayılan 100). Her sayfanın kendi `<style>` bloğunda `html.dark-mode` override'ları vardır (light tasarım korunur).

**Tahsilat / Makbuz kesme:** `Makbuz.Olustur` başlık açar → `AidatSatirEkle`/`EkSatirEkle` ile `MakbuzSatir` kalemleri eklenir (`EkMiAidatMi` ayırır) → makbuz tutarı toplanır, `borcduzenle` ile dairenin borcu düşer → `MakbuzOnayKaldir` ayarına göre `OnayliMi` durumu. `TopluMakbuz` bunu bir dairenin birden çok borcu için tek seferde yapar.

**Kısmi (parça) tahsilat (`TopluMakbuz.Olustur` → `odenecekTutar`):** TopluMakbuz ekranında checkbox'larla borçlar seçilir; **"Ödenen Tutar"** kutusu boş bırakılırsa veya seçilen toplam ≥ ise **tam tahsilat** (mevcut davranış). Girilen tutar seçilen toplamdan **az** ise **kısmi mod** devreye girer: seçilen aidat+ek kalemleri **en eski dönemden (Yıl, ay kodu artan) en yeniye** sıralanır; ödenen tutar eski dönemleri sırayla **tam kapatır** (`Durum="P"`), ödenenin yetmediği **son (en yeni) dönem** kısmi ödenir — o `Aidat`/`Ek` kaydı `Durum="A"` **kalır** ama tutarı ödenen kadar **düşürülür** (kalan borç açık kalır), karşılığında makbuza `AyAdi = "<Ay> - Kısmi Ödeme"` satırı yazılır (çıktıda karışmasın diye). Ödenen bittikten sonraki seçili dönemlere dokunulmaz (hepsi "A" kalır, makbuza girmez). `Makbuz.MabuzTutar` = gerçekte ödenen; `Daireler.Borc -= ödenen`. Ay kodu, olası `"Mayıs - 2"` / `"Mayıs - Kısmi Ödeme"` eklerine rağmen `AyKoduBul` (StartsWith) ile bulunur. Tutar parse'ı binlik nokta ayracını temizler (`TutarParse`). Kısmi kalan, makbuz PDF'indeki "Ödenmeyen Dönemler"de düşürülmüş tutarla görünür. Not: kalemler `OdemeKalemi` özel sınıfıyla birleşik sıralanır; tek transaction + toplu `SaveChanges`.

**Gider:** `GiderEkle` bir `GiderTuru`'ne bağlı `Gider` yazar; gelir-gider raporlarında `Tahsilat` (gelir) ile karşılaştırılır. `GiderEkle` sonrası, eklenen giderin ID'si `TempData["YeniGiderMakbuzID"]` ile view'a taşınır ve makbuz PDF'i yeni sekmede otomatik açılır.

**Sabit gider:** Giderler ekranında `SabitGider` şablonları modern **Card Grid** düzeninde (**1 satırda 5 adet**) listelenir. Üst barda anlık canlı arama (açıklama ve kategori filtresi) ve durum sekmeleri (**Tümü, Ödenenler, Ödenmeyenler, Yaklaşan/Geciken**) yer alır. Her kart üzerinde kategori, tutar, son ödeme tarihi / kalan gün / gecikme durumu rozeti ve bu ayın ödeme durumu (**ÖDENDİ / ÖDENMEDİ**) gösterilir. Kartın üzerine tıklandığında veya Öde dendiğinde açılan modal üzerinden **tutar değiştirilerek** (ör. bu aya özel fatura bedeliyle) `SabitGiderOde` ile anında ödenebilir ve makbuzu açılır. Ayrıca normal gider ekleme formundan aynı kategoride gider girilirse, akıllı açıklama eşleştirme mantığıyla bu ayki sabit gider otomatik olarak **"ÖDENDİ"** statüsüne geçer. DB tablosu `SabitGider_tablo.sql` ile oluşturulur; `VeriBaslangic` ile `SonOdemeGunu` (1–31) kolonu otomatik eklenir.

**Makbuz PDF içeriği (GeneratePdf — MakbuzController + DaireController'da KOPYALANMIŞ):** Üst blok iki sütunlu tablo: solda **Daire No / Ad Soyad / Toplam Borç / NOT** (ve varsa `Notlar.BorcAciklama`), sağ köşede **KAŞE - İMZA**. Tutarlar `tr-TR` kültürüyle `#,##0.##` (binlik nokta ayracı, ör. `1.000 TL`). Tablonun altında, **VUK notunun ("Bu belge 213 sayılı...") hemen üstünde**, tam genişlikte, **altı çizili** ve küçük punto (9pt) ile **"Ödenmeyen Dönemler"** satırı: dairenin açık (`Durum="A"`) `Aidat` + `Ek` kayıtlarından `Yıl - Ay Tutar TL` biçiminde yan yana; demirbaşlar `(Demirbaş)` ile işaretlenir (ör. `2026 - Şubat 1.000 TL, 2026 - Ocak 500 TL (Demirbaş)`). Daire panelinde (DaireController) VUK notu olmadığından ödenmeyen dönemler en altta durur. **İki controller da aynı mantığı taşır — birini değiştirince diğerini de güncelle.**

**Daire ödeme durumu takvimi (DaireOdemeDurumu):** Daire no ile sorgulanır; dairenin ödeme geçmişini görsel takvimle sunar. Veri controller'da JSON olarak (Newtonsoft) view'a aktarılır, takvim JS ile çizilir. İki ayrı veri birlikte gösterilir: (1) **ödeme günü** = `Makbuz.MakbuzTarihi` (makbuzun kesildiği gün) → ilgili ayın mini takviminde yeşil işaretli gün, tıklanınca makbuz no + tutar; (2) **ay başlığı rengi** = o ayın `Aidat` durumu (P=yeşil "ÖDENDİ" / A=kırmızı "ÖDENMEDİ" / kayıt yok=gri). **Önemli nüans:** geçmiş aylar ileri bir tarihte toplu ödenirse (ör. Mayıs+Haziran+Temmuz hepsi Temmuz'da) yeşil gün yalnızca **ödemenin yapıldığı Temmuz takviminde** çıkar; Mayıs/Haziran'da yeşil gün olmaz ama o ayların başlıkları `Aidat` durumu `P` olduğu için yine yeşil "ÖDENDİ" olur. Yıl sekmeleri + özet kutuları (toplam ödeme adedi, tahsil edilen tutar, ödenen/ödenmeyen aidat ayı) içerir. Menü: **Diğer → Ödeme Durumu**.

**Aidat Hesaplama / Tahmini Aidat (`AidatHesaplama` — AnaSayfa):** Seçilen yılın giderlerini `GiderTuru`'ne göre gruplayıp (demirbaş ayrı tutulur), toplanan gelirle ve geçmiş yılla kıyaslayarak daire başına gereken aidatı ve **zamlı tahmini aidatı** hesaplar. Tek sayfa, canlı (JS) hesaplayıcı; sunucu baz sayıları üretir, istemci oran/toggle değişince anında yeniden hesaplar. Menü: **Yönetim İşlemleri → Aidat Hesaplama**. View modeli: salt-okunur DTO `Models/AidatHesaplamaGrup.cs` (Ad/Tutar/Demirbas). Kritik mantık:
- **Demirbaş ayrımı:** Bir gider türü, `GiderTuruID == 6` **veya** adı "demirbaş" içeriyorsa (normalize: küçük harf + `ş→s`, `DemirbasMi(ad)`) demirbaş sayılır → **varsayılan olarak aidat tabanına girmez**. "Demirbaşı aidata dahil et" anahtarı (varsayılan kapalı) açılınca demirbaş **gideri** hesaba katılır ve karşılık gelen demirbaş **geliri** de (`toplananDemirbas`) karşılama hesabına eklenir.
- **Gelir hesabı:** `AidatGelirHesapla(BinaID, yil, out aidat, out demirbas)` yardımcısı — DetayliGelirGider ile aynı mantık (makbuz satırları `EkMiAidatMi` A/E + tahsilat `DemirbasMi`). Özet kartında "Toplanan Gelir" tek kartta toplam + parantez içinde `(Aidat: X · Demirbaş: Y)`.
- **Zam tabanı = belirlenmiş aidat, toplanan gelir DEĞİL:** Herkes düzenli ödemediğinden zam `MevcutAidat` üzerine uygulanır. `MevcutAidat` önceliği: `AidatTanim`'da **seçili yıl içinde** tanımlı en son ayın tutarı (seçili yıl bu yılsa içinde bulunulan aya kadar, diğer yıllarda Aralık'a kadar) (`MevcutAidatKaynak="tanim"`); yoksa en son açılan dönemin `Aidat` kayıtlarında **en sık tekrar eden tutar (mod)** (ödenen+ödenmeyen `A`/`P`, `"mod"`) → **Zamlı Tahmini Aidat = MevcutAidat × (1 + oran%)**. Belirlenmiş aidat yoksa taban gidere göre "gereken"e düşer (bilgi notu gösterilir). Toplanan gelir yalnızca bilgi/karşılama oranı için kullanılır.
- **Adil geçmiş yıl kıyası (eksik ay sorunu):** Yıllar aynı sayıda ay içermeyebilir (ör. bina 11 ay aktif). Kıyas ham toplamdan değil **aylık ortalama işletme gideri** (toplam ÷ o yıl gideri olan farklı ay sayısı) üzerinden yapılır; **otomatik zam oranı (`OtoArtis`) bu aylık ortalama farkından** gelir. Ay sayıları eşit değilse sarı uyarı + ortak (küçük) ay referansı not düşülür; eşitse yeşil "birebir" notu. Ayrıca **ay bazında döküm tablosu** (Ocak–Aralık, geçen yıl vs seçili yıl işletme gideri, % değişim; veri olmayan ay "veri yok", ortalamaya katılmaz) gösterilir.

**Aidat Tanımlama (`AidatTanimlama` GET / `AidatTanimKaydet` POST — AnaSayfa):** Yıl seçilir, 12 ayın aidatı ızgara kutularda girilip tek seferde kaydedilir (`int Yil, string[] Tutarlar` — 12 elemanlı, binlik nokta `TutarParse` ile temizlenir). Dolu ay upsert, **boş bırakılan ayın tanımı silinir**; tek `SaveChanges` + `Hareketler` log. "Toplu Doldur" kutusu (boş aylara / tüm aylara). Her ay kartında "Dönem açık" / "Bu ay" rozeti ve bilgi amaçlı **"Uygulanan"** (o ay fiilen borçlandırılan mod tutar; tanımdan farklıysa turuncu) gösterilir. Tanım değişikliği **açılmış dönemlerin Aidat kayıtlarını değiştirmez**. **Kilitler (view + sunucu):** geçmiş yıllar (`Yil < bu yıl`) yalnızca görüntülenir (Kaydet/Toplu Doldur gizli, POST reddedilir); **dönemi eklenmiş aylar** (`Kasa`'da o yıl+ay satırı var) her yılda `readonly` + kilit ikonu gösterilir, POST'ta o ayların değeri yok sayılır. Toplu Doldur/Temizle kilitli aylara dokunmaz (`.ay-tutar:not([readonly])`). Menü: **Yönetim İşlemleri → Aidat Tanımlama**.

**Yıllık Kategori Giderleri Raporu (YillikTureGoreGiderler / YillikTureGoreGiderlerPDF):** Seçilen yıla ait tüm aktif (`Durum="A"`) giderleri veritabanında tanımlı `GiderTuru` bazında gruplayarak listeler. Web ekranında Bootstrap Card + Tablo yapısında S.No, Açıklama, Tarih ve Tutar kolonlarıyla sunulur. `YillikTureGoreGiderlerPDF` aksiyonu, iTextSharp `PdfPTable` ile gruplandırılmış, sayfa kesintilerinde tablo başlıklarını otomatik koruyan (`HeaderRows=2`), inline önizlenebilir yeni sekme PDF çıktısı verir.

**Raporlama:** Her Raporlar aksiyonu ekranda gösterir; eş `*PDF` aksiyonu iTextSharp ile PDF, borçlu listeleri ClosedXML/EPPlus ile Excel üretir.

**Borçlu Daireler (`BorcluDaireler` - AnaSayfa):** Borcu olan daireleri (`Borc > 0`) açık aidat ve ek (demirbaş) kayıtlarıyla eşleştirerek geciken ay sayısı ve dönem bazında listeler. Model olarak salt-okunur DTO `Models/BorcluDaireListe.cs` kullanılır. Üst filtre sekmeleri (**Tüm Borçlular**, **1 Aydan Fazla Borcu Olanlar (Kritik)**, **Yalnızca 1 Ay Borcu Olanlar**) ile anında filtrelenebilir. Eşlik eden `BorcluDairelerPDF` ve `BorcluDairelerExcel` aksiyonları da `?filtre=coklu` parametresiyle seçili filtreye göre filtrelenmiş PDF ve Excel çıktısı üretir. WhatsApp hatırlatma butonunda geciken ay sayısı mesaj metnine otomatik yansıtılır.

**En Sadık Ödeyenler (`EnSadikOdeyenler` / `*PDF` / `*Excel` — Raporlar):** Seçilen yıl için dairelerin aidat ödeme disiplinini ve hızını puanlayarak sıralar; salt-okunur DTO `Models/SadikOdeyenListe.cs` kullanılır. Yıllık peşin ödeyenler ayrı değerlendirilir; PDF (iTextSharp) ve Excel (ClosedXML) çıktısı üretir.

**Finansal & Risk Analizi (`FinansalRiskAnalizi` / `TarihBazliKasaGetir` — Raporlar):** Yıl seçmeli (`int? yil`) grafikli (ApexCharts) gelir-gider ve risk analiz ekranıdır; DTO olarak `Models/FinansalRiskAnalizViewModel.cs`, görünüm olarak `Views/Raporlar/FinansalRiskAnalizi.cshtml` kullanılır (`html.dark-mode` uyumlu, `.analiz-card` / `.risk-kpi-card` kart düzeni). Tüm tutarlar kuruşlu (`N2` / `formatTL` 2 ondalık) gösterilir.
- **Sabit vs Ekstra Gider ayrımı (3 kademeli):** (1) `Gider.SabitGiderID` bağlı olanlar, (2) `SabitGiderID` boşsa ay/genel kelimeler arındırılarak `SabitGider` şablonlarıyla birebir/içerme/kelime örtüşmesiyle eşleşenler (`BenzerSabitGiderBul`), (3) demirbaş dışı olup aynı `(GiderTuruID, GiderTutar)` ile birden fazla ayda tekrar edenler otomatik sabit gider sayılır (`OtomatikTespitMi=true`). Kalan tüm giderler tarih+kategori+açıklamayla ekstra gider zaman çizelgesine düşer.
- **Gelir gideri karşılayacak mı? & Erken dönem önceki yıl desteği:** Ödeme yapacak daire × güncel birim aidat × gerçekleşen tahsilat oranı ile tahmini aylık gelir hesaplanır; aylık sabit gider + ortalama ekstra giderle kıyaslanıp 0–100 **Sağlık Skoru**, karşılama oranı ve kasa dayanım süresi (ay) üretilir. Yılın ilk 4 ayında (`buAy <= 4`) veya yeni yıl tahakkuku henüz azsa (`< 3` ay), birim aidat, tahsilat oranı, ekstra gider ortalaması ve tekrarlayan gider tespiti otomatik olarak bir önceki yılın (son 12 ay) verileriyle desteklenir (`ProjeksiyonKaynakNotu`).
- **Planlanan Harcama & Taksit Simülatörü:** Veritabanına yazmadan anlık JS simülasyonu yapar. Planlanan ödeme tutarı **Demirbaş Kasası (`GuncelDemirbasKasasi`)** ve **Aidat Kasası (`GuncelAidatKasasi`)** arasında bölüştürülür; peşin veya `2–24` taksit + opsiyonel daire başı ek demirbaş ile kasanın karşılayıp karşılamadığı yorumlanır ve karşılaştırmalı ApexCharts çizgi grafiği çizilir.
- **Belirli Tarihteki Kasa Sorgulama (`TarihBazliKasaGetir` / `TarihliKasaHesapla`):** Seçilen tarihin ayı (veya en yakın önceki `Kasa` devir satırı; yoksa `AcilisBakiye`) baz alınarak yalnızca dönem başından seçilen tarihe kadar olan `MakbuzSatir`, `Tahsilat` ve `Gider` hareketleri toplanır; hızlı şekilde Toplam Kasa, Aidat Kasası ve Demirbaş Kasası döndürülür.
- **Grafikler & Risk Tabloları:** Aylık Gelir vs Sabit & Ekstra Gider + Net Fark (kombine), Kasa Devir Bakiyesi Seyri (alan), Gider Türü Dağılımı (10 renkli donut, orta toplam etiketli), Daire Borç Yaşlandırma (`Borçsuz`, `1 Ay`, `2-3 Ay`, `4+ Ay`), Sabit Giderler kart listesi ve En Yüksek Riskli İlk 10 Daire (`DaireOdemeDurumu` linkli). Menü: **Raporlar → Finansal & Risk Analizi**.

---

## 8. Konvansiyonlar

- **Çift gönderim koruması:** Kayıt oluşturan formlarda submit butonu kilitlenerek çift kayıt önlenir.
- **Dark mode & Frontend Tasarım Kuralları:** Ayrı katman (`html.dark-mode`) olarak eklenir; mevcut light tasarım (`#f6f9ff` zemin, `#fff` kartlar, `#444` metin) asla bozulmaz.
  - **Karanlık Mod CSS Değişkenleri (`darkmode.css`):**
    - `--dm-bg: #12151c` (sayfa zemini)
    - `--dm-surface: #1b1f2a` (kart, modal, panel, dropdown yüzeyleri)
    - `--dm-surface-2: #232838` (input, hover, tablo `th`, buton zeminleri)
    - `--dm-border: #2c3242` (kenarlıklar, ayraç çizgileri)
    - `--dm-text: #e4e6eb` (ana metin, başlıklar)
    - `--dm-muted: #9aa3b2` (soluk metin, label, placeholder)
    - `--dm-primary: #6d8bff` (vurgu rengi, linkler, aktif sekmeler)
  - **YASAKLI Sınıflar:** `bg-dark`, `bg-black`, `bg-light`, `bg-white`, `bg-dark-light`, `bg-secondary-light`, `table-dark`, `table-light`. Aydınlık modda siyah lekeler oluşturur, karanlık modda ise `#212529` sabit rengiyle temanın `--dm-surface` paletini bozar veya parlamaya (flashbang) yol açar. Yeni sayfalarda ASLA kullanılmaz.
  - **YASAKLI Kalıplar:** Satır içi (inline) `style="background: ...; color: ...;"` verilmez (`darkmode.css` ezemez, karanlık modda patlar).
  - **Metin Renkleri:** Sabit `text-dark`/`text-black` (koyu modda koyu zeminde görünmez olur) veya genel alanda sabit `text-white`/`text-light` (açık modda beyaz zeminde görünmez olur) kullanılmaz.
  - **Standart Yöntem:** Kartlar için `.card` veya `.table-card`, formlar için `.form-control` / `.form-select`, tablolar için `.table` / `.modern-table` kullanılır. Özel stiller için view içine `<style>` açılıp önce standart aydınlık stil yazılır, ardından `html.dark-mode .sinif { background: var(--dm-surface) !important; color: var(--dm-text) !important; border-color: var(--dm-border) !important; }` katmanı eklenir. Rozetlerde `badge bg-primary bg-opacity-10 text-primary` gibi opak sınıflar tercih edilir.
- **Favori sayfalar (`favorites.js`/`favorites.css`):** `#favToggle` butonu + localStorage (`favoriSayfalar`) tabanlı; panel tamamen JS ile üretilir. Butonun sağ üst köşesinde **favori sayısı rozeti** (`.fav-count-badge`) vardır; ekleme/silme, sayfa açılışı ve `storage` olayında güncellenir, 0'da gizlenir, 99+ kırpılır.
- Route: tek default route, varsayılan controller `AnaSayfa`, action `Index`.
- Çok kiracılı (multi-tenant) izolasyon tamamen `BinaID` filtresine dayanır — yeni sorgu yazarken BinaID filtresini atlamayın.

### Performans kuralları
- **Döngü içinde `SaveChanges()` çağırma.** `foreach` içinde her kayıt için ayrı `SaveChanges()`, satır sayısı kadar DB gidiş-dönüşü demektir. Değişiklikleri EF'e biriktir, döngü bittikten sonra **tek** `SaveChanges()` çağır. Aynı şekilde tek bir aksiyonda ardışık `SaveChanges()`'leri birleştir — hem hızlı hem atomik olur.
- **Salt-okunur sorgulara `AsNoTracking()` ekle, yazma sorgularına asla.** Yalnızca ekrana basılıp sonradan değiştirilmeyen listelere (ViewBag'e atanan `*View` ve liste sorguları) `AsNoTracking()` uygulanır; EF change-tracking yükünü kaldırır. Kaydı çekip üzerinde değişiklik yapıp `SaveChanges()` edilen sorgulara **eklenmez**, yoksa güncelleme kaydedilmez.
- **Nadir değişen global veriyi cache'le ve değiştiren yerde temizle.** `Duyurular` gibi seyrek değişen veri her sayfa açılışında sorgulanmaz; `HttpRuntime.Cache` ile kısa süreli (ör. 5 dk) cache'lenir. Veriyi değiştiren aksiyonda (ekleme/pasife alma/aktife alma) `Cache.Remove(...)` ile cache boşaltılır ki değişiklik anında yansısın.