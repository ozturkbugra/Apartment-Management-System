# Tasarım Sistemi & Dark Mode Kuralları

## 1. Temel İlke
Mevcut açık (light) tasarım (`#f6f9ff` zemin, `#fff` kartlar, `#444` metin) **hiç bozulmadan** korunur; karanlık mod ayrı bir CSS katmanı (`html.dark-mode`) olarak eklenir.

## 2. Dark Mode Altyapısı
* Tema anahtarı: `Content/Admin/assets/js/darkmode.js` (`localStorage` anahtarı `'tema'` → `'dark'` | `'light'`, kök element `html.dark-mode` sınıfı).
* **Karanlık Mod CSS Değişkenleri (`Content/Admin/assets/css/darkmode.css`):**
  * `--dm-bg: #12151c` (sayfa zemini)
  * `--dm-surface: #1b1f2a` (kart, modal, panel, dropdown yüzeyleri)
  * `--dm-surface-2: #232838` (input, hover, tablo `th`, buton zeminleri)
  * `--dm-border: #2c3242` (kenarlıklar, ayraç çizgileri)
  * `--dm-text: #e4e6eb` (ana metin, başlıklar)
  * `--dm-muted: #9aa3b2` (soluk metin, label, placeholder)
  * `--dm-primary: #6d8bff` (vurgu rengi, linkler, aktif sekmeler)

## 3. Yasaklı Sınıflar & Kalıplar
* **YASAKLI Sınıflar:** `bg-dark`, `bg-black`, `bg-light`, `bg-white`, `bg-dark-light`, `bg-secondary-light`, `table-dark`, `table-light`. Aydınlık modda siyah lekeler oluşturur, karanlık modda `#212529` sabit rengiyle `--dm-surface` paletini bozar. Yeni sayfalarda **ASLA** kullanılmaz.
* **YASAKLI Kalıplar:** Satır içi (inline) `style="background: ...; color: ...;"` verilmez (`darkmode.css` ezemez, karanlık modda patlar).
* **Metin Renkleri:** Sabit `text-dark`/`text-black` (koyu modda koyu zeminde görünmez olur) veya genel alanda sabit `text-white`/`text-light` (açık modda beyaz zeminde görünmez olur) kullanılmaz.

## 4. Standart Bileşen Yöntemi
* Kartlar için `.card` veya `.table-card`, formlar için `.form-control` / `.form-select`, tablolar için `.table` / `.modern-table` kullanılır.
* Rozetlerde `badge bg-primary bg-opacity-10 text-primary` gibi opak sınıflar tercih edilir.
* Özel stiller için view içine `<style>` açılıp önce standart aydınlık stil yazılır, ardından karanlık mod katmanı eklenir:
  ```css
  html.dark-mode .sinif {
      background: var(--dm-surface) !important;
      color: var(--dm-text) !important;
      border-color: var(--dm-border) !important;
  }
  ```
* `Content/Admin` altındaki boş şablon HTML dosyaları atlanır; yalnızca `Content/Admin/assets` okunur.
