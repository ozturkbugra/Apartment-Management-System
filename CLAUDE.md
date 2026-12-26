# CLAUDE.md — ApartmanAidatTakip (Ana Rehber & İndeks)

> Geliştirici: Buğra Öztürk · Dil: Türkçe UI · Model: ASP.NET MVC 5 (.NET Framework 4.7.2)

Bu dosya yalnızca **kritik kuralları** ve **doküman haritasını** tutar. Token tasarrufu için yalnızca ilgili alt dokümanı okuyun:

| İlgili Alan | Doküman |
|-------------|---------|
| Teknoloji yığını, proje düzeni, DB tabloları/`*View`, kimlik doğrulama | [docs/mimari.md](docs/mimari.md) |
| Controller'lar, iş akışları, `DonemTarihHelper`, `Kasa`/devir, performans kuralları | [docs/backend.md](docs/backend.md) |
| Dark mode (`--dm-*`), yasaklı CSS sınıfları, kart/tablo/rozet standartları | [docs/design.md](docs/design.md) |
| İstemci listeleri, tarih seçiciler, `offline-guard.js`, `favorites.js`, JS desenleri | [docs/frontend.md](docs/frontend.md) |

---

## Kritik Kurallar (Her İşlemde Geçerli)
- **Git Commit Yasaktır:** Bu projede hiçbir zaman `git commit` veya otomatik commit komutu atılmamalıdır.
- **`.csproj` Kaydı:** Yeni bir sayfa, component veya kod dosyası oluşturulduğunda/eklendiğinde mutlaka `ApartmanAidatTakip/ApartmanAidatTakip.csproj` dosyasına (`<Content Include="..." />` veya `<Compile Include="..." />`) kaydedilmelidir.
- **Üretilen dosyaları elle düzenleme:** `Model1.Context.cs`, `Model1.Designer.cs`, `Model1.cs` (EDMX değiştiyse entity/view `<DefiningQuery>` dahil senkron tutulur veya T4'ten yeniden üretilir).
- **UTF-8 (BOM'lu) kayıt:** Yeni `.cs` / `.cshtml` dosyaları UTF-8 BOM ile kaydedilmelidir, yoksa Türkçe karakterler bozulur.
- **Çok kiracılı izolasyon (`BinaID`):** Neredeyse tüm sorgular giriş yapılan binaya göre (`BinaID`) filtrelenir — yeni sorgu yazarken atlamayın.
- **Açık tasarım + Dark mode:** Mevcut light tasarım hiç bozulmaz; dark mode ayrı katman (`html.dark-mode`) olarak eklenir (`localStorage` anahtarı `'tema'`).
- **Controller başına DbContext:** Her controller kendi `AptVTEntities db = new AptVTEntities();` alanını açar (DI yok).
- **Doküman Güncelleme:** Önemli yapısal veya tasarımsal bir değişiklik yapıldığında, ilgili alt doküman (`docs/mimari.md`, `docs/backend.md`, `docs/design.md`, `docs/frontend.md`) her seferinde güncellenmelidir.
