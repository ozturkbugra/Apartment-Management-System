# Backend İş Mantığı & Controller'lar

## 1. Controller'lar ve Sorumluluklar

| Controller | Rol |
|-----------|-----|
| **AnaSayfa** (~3000+ satır) | Ana yönetici uygulaması: aidat (`DaireBorclandir`, `TopluGecmisBorclandir`, `DonemEkle`, `DonemIptal`, `AidatDuzenle/Sil`, `AidatTopluSil`), ekler (`Ek*`, `EkTopluSil`), giderler (`Giderler`, `GiderEkle/Guncelle/Sil`, `GiderMakbuz`), sabit giderler (`SabitGiderEkle/Guncelle/Sil`, `SabitGiderOlustur`, `SabitGiderOde`), tahsilatlar (`Tahsilat*`), sakinler (`Sakinler`, `SakinEkle`, `SakinEkleExcel`, `SakinDuzenle`, `EkSakinEkle/Sil`), açılış bakiyesi, notlar, peşin ödemeler, `BorcluDaireler` (+PDF/Excel), `DaireSorgu`, `DaireOdemeDurumu`, `AidatHesaplama`, `AidatTanimlama/AidatTanimKaydet`, `GecikmeZammı` |
| **Admin** | Superadmin paneli: Binalar ve Kullanicilar yönetimi, soft-delete + geri alma, Duyurular, Hareketler, 2FA + rate limit + şifre sıfırlama |
| **Makbuz** | Tek makbuz yaşam döngüsü: `Olustur`/`Ekle`, satır ekleme (`AidatSatirEkle`, `EkSatirEkle`), `SatirCikar`, `MakbuzSil`, `GeneratePdf`, `Ara` |
| **TopluMakbuz** | Bir daire için seçili aidat/eklerden toplu ve kısmi makbuz üretimi |
| **Raporlar** | Ekran + `*PDF` aksiyonları: `GelirGider`, `DetayliGelirGider`, `DenetciRaporu`, `TureGoreGiderler`, `YillikTureGoreGiderler`, `DevirBakiyeleri`, `TureGoreGelirGiderTarihBazli`, `EnSadikOdeyenler`, `FinansalRiskAnalizi` |
| **Daire** | Sakin (kiracı) tarafı: giriş, mobil-first `Index`, `MakbuzGor`, `Makbuz` (PDF), `PinDegistir`/`PinGuncelle` |
| **Ayarlar** | `AyarlariGuncelle` (`MakbuzOnayKaldir`, `YoneticiAidatEkleme`), 2FA yönetimi, `VeriYedekle` (12 sekmeli `.xlsx`) |
| **MobilApi** | `[HttpPost] GetBorcluDaireler` JSON ucu |
| **Hata** | Özel hata sayfaları (`Index`, `SayfaBulunamadi` 404, `SunucuHatasi` 500, `BaglantiYok` offline) |

---

## 2. Ortak Yardımcı Metotlar (Controller'larda Kopyalı + Merkezi Helper)

Controller'larda kopyalanmış metotlar (birini değiştirirken kardeşlerini de kontrol et):
* `Sabit()` — lisans kalan gün, aktif `Duyurular` (cookie'deki BinaID).
* `DonemEklendiMi()` — geçerli ayın `Kasa` satırı kontrolü (`ViewBag.DonemSorgu`).
* `borcduzenle(int DaireID)` — `Durum=="A"` aidat + ek toplamından `Daireler.Borc` hesaplar.
* `bosmakbuzsil()` — boş makbuzları siler.
* `DonemKasaOlustur(yil, ay, BinaID, acilis)` (AnaSayfa private) — devir bakiyesini hesaplayıp `Kasa` satırı oluşturur.

Merkezi **`Helpers/DonemTarihHelper.cs`**:
* `AktifIslemAraligi(db, binaID)` — En son açılan `Kasa` ayının 1. günü (`MinTarih`) ile ay sonu/bugün (`MaxTarih`) aralığını döner. Yeni ay henüz açılmadıysa önceki açık `Kasa` ayında işlem yapılmasına izin verir, açılmamış aya geçilmesini engeller.
* `TarihDogrula(...)` — Seçilen belge tarihini aktif aralığa göre doğrular; geçersizse açıklayıcı hata döner.
* `MakbuzNoDuzenle` / `GiderNoDuzenle` / `TahsilatNoDuzenle` — Tüm yılları taramak yerine yalnızca `>= MinTarih` kayıtlarını çeker, `< MinTarih` içindeki en büyük `No`'nun (`Max(No)`) üzerine `Tarih` + `ID` sırasıyla numaralandırır.
* Her yeni `Makbuz`, `Gider`, `Tahsilat` kaydında `IslemTarihi = DateTime.Now` (gerçek sistem zamanı) mühürlenir.

---

## 3. Temel İş Akışları

* **Dönem açma (`DonemEkle`):** GET'te önce `AidatTanim` sonra en son dönem `Aidat` modu önerilir. POST'ta atlanan ara aylar varsa sırayla `DonemKasaOlustur` + borçlandırma yapılır (ara aylar `AidatTanim`, hedef ay girilen tutar; `Ek` sadece hedef aya). Tek transaction + toplu `SaveChanges`.
* **Aylık peşin ödeme (`AylikPesinOdemeler`):** `DonemEkle` sırasında `Durum="P"` aidat eklenir (borç artmaz) ve tek onaylı makbuz kesilir.
* **Dönem iptali (`DonemIptal`):** Yalnızca **en son açılan dönemi** geri alır. Parola (MD5) + 2FA doğrulamalı. İptal edilen dönem dışındaki bir aidat/ek'i kapatan satırların `Durum`u tekrar `"A"` yapılır; belge noları ve borçlar yeniden hesaplanır.
* **Toplu geçmiş borçlandırma (`TopluGecmisBorclandir`):** `Kasa` açmaz, sadece daire bazlı `Aidat`/`Ek` + `Borc` yazar. Gelecek ay engelli; mükerrer dönem varsa `"Mayıs - 2"` biçiminde sıralı ek numara verir.
* **Toplu silme (`AidatTopluSil` / `EkTopluSil`):** Makbuzu olan kayıtları atlar (`HashSet` tek sorgu), soft-delete (`Durum="S"`) yapar.
* **Kısmi tahsilat (`TopluMakbuz.Olustur` → `odenecekTutar`):** En eski dönemden en yeniye sıralar, tam kapanmayan son döneme `"<Ay> - Kısmi Ödeme"` satırı yazar ve açık `Aidat`/`Ek` tutarını düşürür.
* **Sabit gider (`SabitGiderOde` / `GiderEkle`):** Seçilen tarihe göre `Gider` yazar, akıllı açıklama eşleşmesiyle o ayki sabit gideri ÖDENDİ yapar ve yeni sekmede makbuz PDF'i açar.
* **Makbuz PDF (`GeneratePdf` — `MakbuzController` + `DaireController`):** İkisi aynı mantığı taşır — birini değiştirince diğerini de güncelle. VUK notunun üstünde açık borçları (`Ödenmeyen Dönemler`) listeler; `DaireSakinGecmisi`'nden `MakbuzTarihi`'ne denk gelen sakini basar.
* **Daire ödeme takvimi (`DaireOdemeDurumu`):** Yeşil gün = `MakbuzTarihi`, ay başlığı rengi = `Aidat` durumu (`P`/`A`).
* **Aidat Hesaplama (`AidatHesaplama`) & Tanımlama (`AidatTanimlama`):** `GiderTuruID == 6` veya adında "demirbaş" geçenler ayrı tutulur; zam tabanı toplanan gelir değil `MevcutAidat`'tır; eksik aylı yıllar aylık ortalama üzerinden kıyaslanır. `AidatTanimlama`'da geçmiş yıllar ve `Kasa`'sı açılmış aylar kilitlidir.
* **Raporlar & Finansal Risk Analizi (`FinansalRiskAnalizi` / `TarihliKasaHesapla`):** Sabit vs ekstra gider 3 kademeli tespit edilir; planlanan harcama/taksit simülatörü ve `TarihBazliKasaGetir` içerir. `BorcluDaireler`, `EnSadikOdeyenler`, `YillikTureGoreGiderler` (+PDF/Excel).

---

## 4. Performans Kuralları

* **Döngü içinde `SaveChanges()` çağırma:** Değişiklikleri biriktir, döngü sonunda tek `SaveChanges()` at.
* **Salt-okunur sorgulara `AsNoTracking()` ekle;** yazma/güncelleme yapılacak sorgulara asla ekleme.
* **Nadir değişen global veriyi cache'le (`HttpRuntime.Cache`)** ve değiştiren aksiyonda `Cache.Remove(...)` ile temizle (ör. `Duyurular`).
