# Frontend Desenleri & İstemci Bileşenleri

## 1. İstemci Tarafı Liste Deseni (`EklenenAidatlar` / `EklenenEkler` / `Sakinler`)
Bu üç listede tema `.datatable` (`simple-datatables`) **kullanılmaz** — çünkü sayfa dışı satırları DOM'dan kaldırıp toplu seçimi bozar. Yerine view içinde kendi hafif **arama + sayfalama + checkbox seçimi** JS'i kuruludur:
* Tüm satırlar DOM'da kalır, sadece `display:none` ile gizlenir (farklı sayfalardaki seçimler de silme formuna dahil olur).
* Arama `data-search` attribute'una göre yapılır; `.row-check` tıklamalarında **shift ile aralık seçme** vardır; sayfa başına seçim + `« 1 2 3 »` sayfalama + `X-Y / toplam` bilgisi bulunur.
* **Sakinler:** sadece arama + sayfalama (checkbox yok); arama yalnızca daire no + ad soyad + Ev Sahibi/Kiracı üzerinden (10/20/30/40/50, varsayılan 10).
* **EklenenAidatlar / EklenenEkler:** checkbox + toplu sil dahil (25/50/100/250/Tümü, varsayılan 100).

## 2. Özel Ekran Etkileşimleri
* **Sabit Gider Kartları (`Giderler.cshtml`):** 1 satırda 5 adet Card Grid; canlı arama + durum sekmeleri (`Tümü`, `Ödenenler`, `Ödenmeyenler`, `Yaklaşan/Geciken`), karttan tutar + tarih değiştirerek ödeme modalı (`SabitGiderOde`).
* **Tarih Seçiciler (`Makbuz`, `TopluMakbuz`, `Giderler`, `Tahsilat`):** `DonemTarihAraligi` (`min`, `max`, `VarsayilanTarih`) ile sınırlı `<input type="date">` kullanılır.
* **Daire Ödeme Durumu Takvimi (`Views/Shared/_OdemeTakvimi.cshtml` — `DaireOdemeDurumu` + `Daire/Index`):** Controller'dan JSON (Newtonsoft) aktarılır, mini aylık takvim JS ile çizilir. Ödeme günlerinin altında ödenen dönem(ler) (`MakbuzSatirView`) listelenir; farklı ayda ödenen aidat/demirbaşların kendi ay kartında da ödeme tarihi gösterilir. Yıl sekmelerinin yanında `html2canvas` tabanlı iki ayrı buton bulunur: **Ekran Görüntüsü Al** (`navigator.clipboard.write` ile panoya kopyalar) ve **İndir** (`daire-<no>-odeme-takvimi-<yil>.png` indirir). Daire sakin panelinde (`Daire/Index`) Ödenen Makbuzlar'ın altında yer alır ve `Scripts/sayfa-rehberi.js` içinde rehber adımları tanımlıdır.
* **Aidat Hesaplama (`AidatHesaplama`):** Sunucu baz sayıları üretir, oran/demirbaş toggle değiştikçe JS canlı yeniden hesaplar.
* **Aidat Tanımlama (`AidatTanimlama`):** 12 aylık ızgara; binlik ayracı (`formatThousands`), kilitli (`readonly`) aylara Toplu Doldur/Temizle dokunmaz (`.ay-tutar:not([readonly])`).
* **Dönem İptal (`DonemIptal`):** SweetAlert çift onay; `onsubmit="return false"` ile Enter spam engelli.

## 3. Ortak İstemci Araçları
* **Çift gönderim koruması:** Kayıt oluşturan formlarda submit butonu (`.js-lock`) kilitlenerek çift kayıt önlenir.
* **Favori sayfalar (`favorites.js` / `favorites.css`):** `#favToggle` butonu + `localStorage` (`favoriSayfalar`) tabanlı; sağ üstte `.fav-count-badge` sayısı (0'da gizli, 99+ kırpılır).
* **Hata & Offline Koruması (`Scripts/offline-guard.js` + `sw.js`):**
  * Tüm shared layout'larda (`_Layout`, `_DaireLayout`, `_AdminLayout`) yüklüdür.
  * `/sw.js` Service Worker'ı `/Hata/BaglantiYok` sayfasını önbelleğe alır; internet kesikken sayfa geçişinde gösterir.
  * Açık ekranda `offline` olayı tetiklendiğinde dark-mode uyumlu tam ekran uyarı katmanı gösterir, `online` olunca otomatik kapatır.
