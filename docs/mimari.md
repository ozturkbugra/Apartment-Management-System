# Mimari & Veri Tabanı Yapısı

## 1. Teknoloji Yığını

| Katman | Teknoloji |
|--------|-----------|
| Framework | ASP.NET MVC 5 (`Microsoft.AspNet.Mvc` 5.2.7), Razor (.cshtml) |
| Veri erişimi | Entity Framework 6 **Database First** — model `Models/Model1.edmx`'ten (T4 `.tt`) üretilir |
| Veri tabanı | Microsoft SQL Server. Connection string adı `AptVTEntities`; yerel: `data source=BUGRA;initial catalog=ApartmanMuhasebe_07122026` |
| PDF | iTextSharp 5 |
| Excel | ClosedXML + EPPlus |
| Frontend | Bootstrap, jQuery 3.4.1, NiceAdmin teması (`Content/Admin/assets`: apexcharts, echarts, quill, tinymce, simple-datatables, boxicons, remixicon) |

---

## 2. Proje Düzeni

```
ApartmanAidatTakip.sln
└── ApartmanAidatTakip/
    ├── App_Start/        RouteConfig (default controller = AnaSayfa/Index), BundleConfig, FilterConfig
    ├── Controllers/      İş mantığı (bkz. backend.md)
    ├── Filters/          BinaYetkiFilter
    ├── Helpers/          BinaCacheHelper, CookieSecurityHelper, DonemTarihHelper, GecikmeZammiHelper, LoginRateLimiter, TelefonHelper, TwoFactorHelper, VeriBaslangic
    ├── Models/           EF entity'leri + DB view entity'leri (*View) + DTO'lar + Model1.edmx
    ├── Views/            Admin/ AnaSayfa/ Ayarlar/ Daire/ Hata/ Makbuz/ Raporlar/ TopluMakbuz/ Shared/
    ├── Scripts/ Content/ İstemci varlıkları (offline-guard.js vb.)
    ├── sw.js             Offline fallback Service Worker (/Hata/BaglantiYok)
    └── Web.config        Connection string + customErrors/httpErrors
```

Shared layout'lar: `_Layout`, `_AdminLayout`, `_DaireLayout`.
Route: tek default route, varsayılan controller `AnaSayfa`, action `Index`.

---

## 3. Veri Tabanı Yapısı

EF Database First. Neredeyse tüm tablolar `BinaID` ile bir binaya (tenant) bağlıdır — **tüm sorgular giriş yapılan binaya göre filtrelenir**.

### 3.1 Ana Tablolar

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

* **Aidat:** `AidatID PK`, `AidatAy` (string), `AidatYil` (int?), `AidatTutar` (decimal?), `DaireNo`, `BinaID`, `Durum`, `ZamEklendiMi` (gecikme zammı işlendi mi).
* **Ek:** `EkID PK`, `EkAy`, `EkYil`, `EkTutar`, `DaireNo`, `BinaID`, `Durum`.
* **AidatTanim:** `ID PK`, `BinaID`, `AidatYil` (int), `AidatAy` (**int 1–12**), `Tutar` (decimal 18,2). `(BinaID, AidatYil, AidatAy)` tekil indeksli. `VeriBaslangic.AidatTanimHazirla()` tablo yoksa oluşturur, boşsa geçmiş `Aidat` kayıtlarından en sık tutarı (mod) aktarır.
* **Kasa:** `KasaID PK`, `KasaAy`, `KasaYil`, `KasaAidat`, `KasaEk`, `KasaToplam`, `BinaID`, `AyKodu`. Dönemin açılıp açılmadığı `DonemEklendiMi()` ile kontrol edilir.
* **AcilisBakiye:** `AcilisBakiyeID PK`, `BinaID`, `EkTutar`, `AidatTutar`, `ToplamTutar`.
* **PesinOdemeler:** `ID PK`, `DaireID`, `Yil`, `BinaID` (yıllık peşin; dönem eklenirken atlanır).
* **AylikPesinOdemeler:** `ID PK`, `DaireID`, `Yil`, `Ay` (1–12), `BinaID` (aylık peşin; dönem eklenirken `Durum="P"` aidat eklenir ve anında onaylı makbuz kesilir; liste DTO: `AylikPesinOdemeListe`).

### 3.3 Tahsilat / Gider / Makbuz

* **Makbuz:** `MakbuzID PK`, `MakbuzNo`, `BinaID`, `DaireID`, `MabuzTutar` (dikkat: kolon yazımı "Mabuz"), `MakbuzTarihi`, `IslemTarihi` (`datetime?` gerçek kayıt zamanı), `Aciklama`, `Durum`, `OnayliMi` (bool?).
* **MakbuzSatir:** `MakbuzSatirID PK`, `MakbuzID` (FK), `AyAdi`, `YilAdi`, `Tutar`, `DaireID`, `BinaID`, `Durum`, `EkMiAidatMi` (`A`/`E`).
* **Tahsilat:** `TahsilatID PK`, `TahsilatAciklama`, `TahsilatTutar`, `TahsilatTarih`, `IslemTarihi` (`datetime?`), `BinaID`, `Durum`, `TahsilatNo`, `DemirbasMi` (bool?).
* **Gider:** `GiderID PK`, `GiderAciklama`, `GiderTuruID` (FK), `GiderTutar`, `GiderTarih`, `IslemTarihi` (`datetime?`), `BinaID`, `Durum`, `GiderNo`, `SabitGiderID` (int?).
* **GiderTuru:** `GiderTuruID PK`, `GiderTuruAdi`, `BinaID`. **Sabit ID bağımlılığı (1–10):** 1=Elektrik, 2=Su, 3=Bakım Onarım, 4=Maaş, 5=SSK, **6=Demirbaş**, 7=Yönetim, 8=Temizlik, 9=Diğer, 10=Yakıt-Isınma. Global (`BinaID=0`), `VeriBaslangic.Calistir()` tarafından seed edilir.
* **SabitGider:** `SabitGiderID PK`, `GiderAciklama`, `GiderTuruID`, `GiderTutar`, `BinaID`, `Durum`, `SonOdemeGunu` (1–31). Şablondur; `SabitGiderOlustur`/`SabitGiderOde` ile `Gider` kaydına dönüşür (`SabitGiderListe` DTO).

### 3.4 Yardımcı Tablolar & Read-Only DB View'ları

* **Hareketler:** `HareketID PK`, `BinaID`, `KullaniciID`, `OlayAciklama`, `Tarih`, `Tur`.
* **Duyurular:** `ID PK`, `Baslik`, `Aciklama`, `Tarih`, `Durum`.
* **Notlar:** `ID PK`, `Aciklama`, `BinaID`, `BorcAciklama`.
* **DigerDaireSakinleri:** `ID PK`, `DaireID`, `AdSoyad`, `Telefon`, `DaireDurum`, `TC`.
* **KullaniciBinalar:** `KullaniciBinaID PK`, `KullaniciID`, `BinaID`, `VarsayilanMi`, `Durum`, `KayitTarihi`.
* **DaireSakinGecmisi:** `ID PK`, `DaireID`, `AdSoyad`, `Telefon`, `BaslangicTarihi`, `BitisTarihi`, `Durum`.
* **Read-only View'lar (`*View`):** `AidatView`, `EkView`, `GiderView`, `HareketView`, `KasaView`, `MakbuzView`, `MakbuzSatirView`, `KullanicilarView`, `TahsilatView`, `PesinOdemelerView`.

---

## 4. Kimlik Doğrulama Modeli (Üç Ayrı Şema)

1. **Yönetici uygulaması** (`AnaSayfa`, `Ayarlar`, `Makbuz`, `Raporlar`, `TopluMakbuz`) — **imzalı cookie + sunucu yetki doğrulamalı**. `AnaSayfa.Login` `KullaniciAdi + Parola` (MD5) ile doğrular; `KullaniciBinalar` ile 1 bina varsa direkt `AnaSayfa/Index`, >1 bina varsa `BinaSec` açılır (`BinaDegistir` destekli). `KullaniciBilgileri` çerezi `MachineKey.Protect` (`Sig`) imzalıdır; `Filters/BinaYetkiFilter` her istekte doğrular (`Admin`, `Daire`, `MobilApi`, `Home`, `Hata` muaf). `LoginRateLimiter` + Google Authenticator 2FA + `SifremiUnuttum`/`SifreYenile` destekli.
2. **Daire paneli** (`DaireController`) — **Session tabanlı**. `TelefonHelper.Normalize10Hane` + `DaireNo` + 4 haneli `GirisKodu` (PIN) + `LoginRateLimiter`. `?bina=` opsiyonel, çoklu eşleşmede `Daire/BinaSec`.
3. **Admin paneli** (`AdminController`) — **Session tabanlı**. `Yetki=="1"` + `Session["AdminID"]` + 2FA + rate limit.
4. **MobilApi** — tek `[HttpPost] GetBorcluDaireler`, sabit paylaşılan şifre (`bugraozturk1905`).

### Çoklu Bina, Dükkan, Sakin Geçmişi ve Veri Yedekleme
* **Admin çoklu bina & benzersiz kullanıcı adı:** `KullaniciAdiKontrol` benzersizliği zorunlu kılar, Select2 `BinaIDler` ile `KullaniciBinalar` senkronize edilir.
* **Dükkan ayrımı:** `DukkanMi` / `DukkanSayisi`, dükkanlar `1001+` başlar; `DonemEkle` sadece `!DukkanMi` dairelere açar.
* **Sakin değişimi:** `SakinDuzenle`'de *"Yeni sakin / kiracı geldi"* işaretlenirse eski sakin `DaireSakinGecmisi`'ne kapatılır, PIN yenilenir; `Daire` paneli `MakbuzTarihi >= BaslangicTarihi` gösterir; `MakbuzController` PDF'te `MakbuzTarihi` dönemindeki sakini basar.
* **Yedekleme (`Ayarlar/VeriYedekle`):** `ClosedXML` ile aktif `BinaID`'ye ait 12 sekmeli `.xlsx` indirir.
