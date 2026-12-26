(function () {
    function modalAc(id) {
        var el = document.getElementById(id);
        if (!el) return;
        if (window.bootstrap && window.bootstrap.Modal) {
            window.bootstrap.Modal.getOrCreateInstance(el).show();
        } else if (window.jQuery) {
            $(el).modal('show');
        }
    }

    function modalKapat(id) {
        var el = document.getElementById(id);
        if (!el) return;
        if (window.bootstrap && window.bootstrap.Modal) {
            var inst = window.bootstrap.Modal.getInstance(el);
            if (inst) inst.hide();
        } else if (window.jQuery) {
            $(el).modal('hide');
        }
    }

    var acikModalId = null;

    function tumRehberModallariniKapat() {
        if (acikModalId) {
            modalKapat(acikModalId);
            acikModalId = null;
        }
    }

    var turlar = {
        '/': [
            { selector: '.info-card, .card', baslik: '1. Kasa ve Dönem Özeti', aciklama: 'Binanızın güncel Kasa bakiyesini (Aidat + Demirbaş), bu ayki tahsilat ve gider toplamlarını buradan anlık izlersiniz.' },
            { selector: '.table', baslik: '2. Son Hareketler', aciklama: 'Son kesilen makbuzlar, girilen giderler ve dönem hareketleri özet tabloda yer alır.' },
            { selector: '#sidebar', baslik: '3. İşlem Menüsü', aciklama: 'Yönetim İşlemleri (dönem, borçlandırma, sakinler), İşlemler (makbuz, gider, tahsilat) ve Raporlar buradan yönetilir.' },
            { selector: '#btnSayfaRehberi', baslik: '4. Her Sayfada Rehber', aciklama: 'Hangi sayfada olursanız olun bu butona basarak o sayfanın adım adım yönlendirmesini başlatabilirsiniz.' },
            { selector: '#favToggle', baslik: '5. Favori Sayfalar', aciklama: 'Sık kullandığınız ekranları yıldızlayarak buradan tek tıkla açabilirsiniz.' },
            { selector: '#darkModeToggle', baslik: '6. Aydınlık / Karanlık Mod', aciklama: 'Tema tercihini buradan değiştirebilirsiniz; tercihiniz tarayıcıda saklanır.' }
        ],
        '/toplumakbuz': [
            { selector: '.search-card', baslik: '1. Daire Seçimi / Arama', aciklama: 'Açılır listeden (Select2) daire no veya ad soyad yazarak seçebilir, ya da alttaki kutuya daire no yazıp arayabilirsiniz.' },
            { selector: '.member-card', baslik: '2. Daire Bilgisi & Güncel Borç', aciklama: 'Seçilen dairenin sakini, durumu ve toplam açık borcu burada görünür.' },
            { selector: '.debt-card, form .table', baslik: '3. Borç Kalemlerini İşaretleyin', aciklama: 'Tahsil edilecek aidat ve demirbaş dönemlerini kutucuklarla seçin. Tekli veya toplu seçim yapabilirsiniz.' },
            { selector: '#odenecekTutar', baslik: '4. Kısmi Ödeme (Opsiyonel)', aciklama: 'Tam tahsilat için boş bırakın. Kısmi ödeme alacaksanız ödenen tutarı yazın; sistem en eski dönemden başlayarak düşer.' },
            { selector: 'input[name="MakbuzTarihi"]', baslik: '5. Makbuz Tarihi Seçimi', aciklama: 'Aktif dönem aralığından tarih seçin. Gerçek kayıt zamanı İşlem Tarihi olarak otomatik mühürlenir.' },
            { selector: '#btnOlustur', baslik: '6. Makbuzu Oluştur', aciklama: 'Seçili borçları kapatmak ve makbuzu kesmek için tıklayın.' },
            { selector: '.table-responsive', baslik: '7. Oluşturulan & İptal Edilen Makbuzlar', aciklama: 'Kesilen makbuzların PDF çıktısını yazdırabilir, detayını açabilir veya aktif dönem içindekileri iptal edebilirsiniz.' }
        ],
        '/makbuz/ekle': [
            { selector: '.card', baslik: '1. Makbuz Başlık Bilgisi', aciklama: 'Makbuz numarası, daire bilgisi ve toplam tutar burada yer alır.' },
            { selector: 'a[href*="GeneratePDF"], a[href*="GeneratePdf"]', baslik: '2. Resmi PDF Yazdır', aciklama: 'Ödenmeyen dönemler dökümüyle birlikte resmi makbuz PDF çıktısını buradan alabilirsiniz.' },
            { selector: '.table', baslik: '3. Makbuz Satırları', aciklama: 'Makbuza bağlı aidat/demirbaş kalemlerini görür, onaysız makbuzda satır ekleyip çıkarabilirsiniz.' }
        ],
        '/makbuz/ara': [
            { selector: 'form', baslik: '1. Makbuz Arama', aciklama: 'Daire no, sakin adı veya makbuz numarası ile geçmiş tüm makbuzları filtreleyin.' },
            { selector: '.table', baslik: '2. Sonuç Listesi', aciklama: 'Bulunan makbuzların detayını açabilir veya PDF çıktısını yazdırabilirsiniz.' }
        ],
        '/anasayfa/giderler': [
            { selector: '[data-bs-target="#EkleModal"]', baslik: '1. Yeni Gider Ekleme', aciklama: 'Yeni bir gider girmek için bu butona basılır. Şimdi pencereyi sizin için açıp alanları göstereceğiz.' },
            { selector: '#EkleModal .modal-content', modalId: 'EkleModal', baslik: '2. Gider Formu & Tarih Seçimi', aciklama: 'Sabit giderle eşleştirebilir, kategori/açıklama/tutar girebilir ve aktif dönem aralığından Gider Tarihi seçebilirsiniz.' },
            { selector: '#sabitGiderSearch', baslik: '3. Sabit Gider Arama & Sekmeler', aciklama: 'Her ay tekrar eden sabit gider şablonlarını buradan arayın ve Ödenen/Ödenmeyen/Geciken durumuna göre filtreleyin.' },
            { selector: '.sabit-gider-card, .row-cols-xl-5', baslik: '4. Sabit Gider Kartları', aciklama: 'Kartlara tıklayarak tutar ve tarih bilgisini değiştirip tek adımda ödeme yapabilir ve makbuz alabilirsiniz.' },
            { selector: '.table-modern', baslik: '5. Aktif Dönem Gider Listesi', aciklama: 'Aktif dönemdeki giderler Gider No sırasıyla listelenir; makbuz yazdırabilir, düzenleyebilir veya silebilirsiniz.' }
        ],
        '/anasayfa/tahsilat': [
            { selector: '[data-bs-target="#EkleModal"]', baslik: '1. Yeni Tahsilat Ekleme', aciklama: 'Aidat dışı bina gelirlerini eklemek için bu butona basılır. Şimdi formu açıp alanları göstereceğiz.' },
            { selector: '#EkleModal .modal-content', modalId: 'EkleModal', baslik: '2. Tahsilat Türü, Tarih ve Tutar', aciklama: 'Aidat veya Demirbaş türünü seçip açıklama, aktif dönemden Tahsilat Tarihi ve tutarı girerek kaydedin.' },
            { selector: '#tahsilatTablosu', baslik: '3. Aktif Dönem Tahsilatları', aciklama: 'Kaydedilen tahsilatlar Tahsilat No sırasıyla burada görünür; makbuz yazdırabilir, düzenleyebilir veya silebilirsiniz.' }
        ],
        '/anasayfa/donemekle': [
            { selector: 'input[name="AidatTutar"], form', baslik: '1. Önerilen Aidat Tutarı', aciklama: 'Aidat Tanımlama varsa o tutar, yoksa son dönemin en sık tutarı (mod) otomatik önerilir. İsterseniz Ek/Demirbaş tutarı da ekleyebilirsiniz.' },
            { selector: 'button[type="submit"]', baslik: '2. Dönemi Başlat', aciklama: 'Tıkladığınızda önceki ayın devir bakiyesi hesaplanıp yeni Kasa satırı açılır ve tüm daireler borçlandırılır. Atlanan aylar varsa otomatik doldurulur.' }
        ],
        '/anasayfa/donemiptal': [
            { selector: 'form', baslik: '1. Parola ve 2FA Doğrulaması', aciklama: 'Yanlış tutarla açılan en son Kasa dönemini geri almak için yönetici parolanızı (ve aktifse Google Authenticator kodunuzu) girin.' },
            { selector: 'button[type="submit"], .btn-danger', baslik: '2. Çift Onaylı Sıfırlama', aciklama: 'Onay sonrası yalnızca en son dönemin kasa, aidat, ek, makbuz, gider ve tahsilat kayıtları silinir.' }
        ],
        '/anasayfa/aidattanimlama': [
            { selector: 'select[name="Yil"], select[name="yil"]', baslik: '1. Yıl Seçimi', aciklama: 'Aylık aidat tutarlarını planlayacağınız yılı seçin.' },
            { selector: '.card, form', baslik: '2. 12 Aylık Planlama & Kilitler', aciklama: 'Dönemi açılmamış aylara tutar yazın veya Toplu Doldur kullanın. Kasa dönemi açılmış aylar kilitlidir.' },
            { selector: 'button[type="submit"]', baslik: '3. Kaydet', aciklama: 'Kaydedilen tutarlar Dönem Ekle ekranında otomatik olarak önerilir.' }
        ],
        '/anasayfa/aidathesaplama': [
            { selector: 'select[name="yil"], select', baslik: '1. Analiz Yılı ve Demirbaş', aciklama: 'Hesaplamaya baz alınacak yılı seçin ve demirbaş giderlerinin dahil edilip edilmeyeceğini belirleyin.' },
            { selector: 'input[type="range"], input[type="number"]', baslik: '2. Canlı Zam Oranı Simülasyonu', aciklama: 'Artış oranını değiştirdikçe daire başına gereken ve zamlı tahmini aidat anlık hesaplanır.' },
            { selector: '.table', baslik: '3. Yıllık Gider Karşılaştırması', aciklama: 'Geçen yıl ile seçili yılın ay bazlı işletme giderlerini buradan karşılaştırabilirsiniz.' }
        ],
        '/anasayfa/sakinler': [
            { selector: 'input[type="search"], input[type="text"]', baslik: '1. Sakin Arama', aciklama: 'Daire numarası veya ad soyada göre anında filtreleme yapın.' },
            { selector: '[data-bs-target="#EkleModal"], a[href*="SakinEkle"]', baslik: '2. Yeni Sakin / Excel Aktarım', aciklama: 'Tek tek sakin veya dükkan ekleyebilir, Excel şablonuyla toplu içeri aktarabilirsiniz.' },
            { selector: '#EkleModal .modal-content', modalId: 'EkleModal', baslik: '3. Sakin Bilgileri', aciklama: 'Daire no, ad soyad, telefon ve durum bilgilerini girerek yeni sakin kaydı oluşturabilirsiniz.' },
            { selector: 'table', baslik: '4. Sakin Listesi & Kiracı Değişimi', aciklama: 'Düzenle ekranından "Yeni sakin / kiracı geldi" seçildiğinde eski sakin arşive alınır ve daire giriş PIN kodu yenilenir.' }
        ],
        '/anasayfa/toplugecmisborclandir': [
            { selector: 'select[name="AidatAy"], select[name="AidatYil"]', baslik: '1. Ay ve Yıl Seçimi', aciklama: 'Borçlandırılacak dönemi seçin (gelecek aylar kapalıdır).' },
            { selector: 'table', baslik: '2. Daire Seçimi ve Toplu Doldur', aciklama: 'Daireleri işaretleyin (Shift ile aralık seçebilirsiniz) ve tutar/tür (Aidat veya Demirbaş) belirleyin.' },
            { selector: 'button[type="submit"]', baslik: '3. Borçları Yaz', aciklama: 'Kasa oluşturmadan yalnızca seçili dairelerin borcunu günceller; aynı dönem tekrar eklenirse sıralı numara verir.' }
        ],
        '/anasayfa/pesinodemeler': [
            { selector: 'form', baslik: '1. Yıllık veya Aylık Peşin Tanımı', aciklama: 'Tüm yılı peşin ödeyenleri üst formdan, yalnızca seçili ayları peşin ödeyenleri aylık ızgaradan işaretleyin.' },
            { selector: 'table', baslik: '2. Kayıtlı Peşin Ödemeler', aciklama: 'Dönem açılırken yıllık peşinli daire atlanır; aylık peşinli daireye ise otomatik ödenmiş/onaylı makbuz kesilir.' }
        ],
        '/anasayfa/eklenenaidatlar': [
            { selector: 'input[type="search"], input[type="text"]', baslik: '1. Aidat Arama & Sayfalama', aciklama: 'Daire no veya aya göre filtreleyin; tüm satırlar DOMda kaldığı için sayfalar arası seçimleriniz kaybolmaz.' },
            { selector: 'table', baslik: '2. Tekli Düzenle veya Toplu Sil', aciklama: 'Makbuzu olmayan kayıtları kutucuklarla (Shift ile aralık seçerek) işaretleyip toplu silebilirsiniz.' }
        ],
        '/anasayfa/eklenenekler': [
            { selector: 'input[type="search"], input[type="text"]', baslik: '1. Demirbaş (Ek) Arama', aciklama: 'Daire veya döneme göre ek/demirbaş kayıtlarını filtreleyin.' },
            { selector: 'table', baslik: '2. Düzenleme & Toplu Silme', aciklama: 'Makbuzu kesilmemiş ek borçları düzenleyebilir veya seçip toplu silebilirsiniz.' }
        ],
        '/anasayfa/borcludaireler': [
            { selector: '.filter-pills-bar', baslik: '1. Gecikme Filtreleri', aciklama: 'Tüm borçlular, 1 aydan fazla kritik borçlular veya yalnızca 1 ay borcu olanlar arasında geçiş yapın.' },
            { selector: 'a[href*="PDF"], a[href*="Excel"]', baslik: '2. Filtreli PDF / Excel Çıktı', aciklama: 'Seçili sekmeye uygun olarak borçlu listesini PDF veya Excel olarak indirin.' },
            { selector: 'table', baslik: '3. WhatsApp Hatırlatma', aciklama: 'Satırlardaki WhatsApp butonuyla geciken ay sayısıyla birlikte hazır hatırlatma mesajı gönderin.' }
        ],
        '/anasayfa/dairesorgu': [
            { selector: 'form', baslik: '1. Daire No Girin', aciklama: 'Sorgulamak istediğiniz dairenin numarasını seçin veya yazın.' },
            { selector: '.table, .card', baslik: '2. Daire Borç & Makbuz Dökümü', aciklama: 'Dairenin açık borçlarını ve geçmiş ödemelerini tek ekranda inceleyin.' }
        ],
        '/anasayfa/daireodemedurumu': [
            { selector: 'form', baslik: '1. Daire Seçimi', aciklama: 'Takvimini görmek istediğiniz daire numarasını girin.' },
            { selector: '.card, .table', baslik: '2. Görsel Ödeme Takvimi', aciklama: 'Yeşil işaretli günler makbuzun kesildiği günü, ay başlıkları ise o ayın aidat ödeme durumunu gösterir.' }
        ],
        '/anasayfa/acilisbakiye': [
            { selector: 'form', baslik: 'Açılış Bakiyesi Tanımlama', aciklama: 'Sisteme geçişteki mevcut Aidat ve Ek (Demirbaş) kasa bakiyesini girin; ilk Kasa devri bu tutarlardan başlar.' }
        ],
        '/anasayfa/notlar': [
            { selector: 'form', baslik: 'Bina Notları & Makbuz Notu', aciklama: 'Yönetim notlarını ve makbuz PDF çıktılarında görünecek genel Borç Açıklaması notunu buradan kaydedin.' }
        ],
        '/raporlar/finansalriskanalizi': [
            { selector: 'select[name="yil"], select', baslik: '1. Analiz Yılı Seçimi', aciklama: 'Mali sağlığını incelemek istediğiniz yılı seçin.' },
            { selector: '.risk-kpi-card, .analiz-card', baslik: '2. Sağlık Skoru & Kasa Dayanımı', aciklama: 'Sabit/ekstra gider dengesi, tahsilat oranı, sağlık skoru ve kasa dayanım süresini takip edin.' },
            { selector: 'input[type="date"]', baslik: '3. Belirli Tarihteki Kasa Sorgusu', aciklama: 'Geçmiş herhangi bir tarihteki toplam, aidat ve demirbaş kasasını anında hesaplayın.' },
            { selector: '#planlananTutar, input[type="number"]', baslik: '4. Harcama & Taksit Simülatörü', aciklama: 'Planlanan büyük bir harcamanın kasayı karşılayıp karşılamayacağını peşin veya taksitli olarak simüle edin.' }
        ],
        '/ayarlar': [
            { selector: '.form-switch, input[type="checkbox"]', baslik: '1. Bina Yetki Anahtarları', aciklama: 'Makbuz onay kaldırma ve yönetici aidat ekleme gibi ayarları buradan açıp kapatabilirsiniz.' },
            { selector: 'a[href*="VeriYedekle"]', baslik: '2. Tam Excel Veri Yedekleme', aciklama: 'Aktif binaya ait tüm verileri 12 sekmeli Excel (.xlsx) dosyası olarak tek tıkla yedekleyin.' }
        ]
    };

    turlar['/anasayfa'] = turlar['/'];
    turlar['/anasayfa/index'] = turlar['/'];
    turlar['/daire'] = [
        { selector: '.daire-hero', baslik: '1. Daire & Bina Özeti', aciklama: 'Hangi binada ve kaç numaralı daire/dükkanda olduğunuzu, ayrıca sakin adınızı bu üst karttan görebilirsiniz.' },
        { selector: '.daire-borc-box', baslik: '2. Güncel Borç Durumu', aciklama: 'Toplam güncel borcunuz burada yer alır. Borcunuz yoksa yeşil "Borcunuz Yok" rozeti ve teşekkür mesajı görünür.' },
        { selector: '.daire-stat-row', baslik: '3. Hızlı Sayaçlar', aciklama: 'Ödenmeyen aidat, ödenmeyen ek/demirbaş ve toplam ödenen makbuz sayılarınızı tek bakışta takip edebilirsiniz.' },
        { selector: '#odenmeyenDonemlerCard', baslik: '4. Ödenmeyen Dönemler', aciklama: 'Henüz ödenmemiş aidat ve demirbaş dönemleriniz tutarlarıyla birlikte burada kartlar halinde listelenir.' },
        { selector: '#makbuzAra', baslik: '5. Makbuz Arama', aciklama: 'Makbuz numarası, dönem adı (örn: Kasım 2026) veya tutar yazarak geçmiş ödemelerinizi anında arayabilirsiniz.' },
        { selector: '#makbuzDonemFiltreWrap', baslik: '6. Ödenen Dönem Filtresi', aciklama: 'Kutuya tıklayıp ay veya yıl yazarak (örn: 2026) istediğiniz döneme ait makbuzu kolayca seçip filtreleyebilirsiniz.' },
        { selector: '#makbuzBasTarih', baslik: '7. Tarih Aralığı & Temizleme', aciklama: 'Başlangıç ve bitiş tarihi seçerek belirli tarihler arasındaki makbuzları görebilir, yanındaki kırmızı X butonuyla tüm filtreleri sıfırlayabilirsiniz.' },
        { selector: '#makbuzGrid', baslik: '8. Makbuzu Aç & PDF İndir', aciklama: 'Her makbuz kartındaki yeşil "Makbuzu Aç" butonuyla detayı ekranda inceleyebilir, kırmızı PDF simgesine basarak indirebilirsiniz.' },
        { selector: '#odemeTakvimiCard', baslik: '9. Ödeme Takvimi (Renkler & Yıllar)', aciklama: 'Üstteki yıl sekmelerinden yıl seçebilirsiniz. Ay başlıkları o ayın aidat durumunu gösterir: Yeşil = Ödendi, Kırmızı = Ödenmedi, Gri = Kayıt yok.' },
        { selector: '#calGrid', baslik: '10. Ödeme Günleri & Dönem Detayı', aciklama: 'Yeşil kutucuklar ödeme yapılan günleri gösterir. Kartın altında hangi tarihte hangi dönemin (ör. Haziran 2026 dönemi) ödendiği yazar; yeşil güne tıklayarak makbuz özetini açabilirsiniz.' },
        { selector: '.daire-pin-btn', baslik: '11. Giriş PIN Değiştir', aciklama: 'İsterseniz 4 haneli giriş PIN kodunuzu buradan güncelleyebilirsiniz. (PIN değişince eski otomatik giriş linkiniz güvenlik için yenilenir.)' },
        { selector: '#darkModeToggle', baslik: '12. Aydınlık / Karanlık Mod', aciklama: 'Göz rahatlığınız için sağ üstteki bu butondan açık veya koyu tema arasında geçiş yapabilirsiniz.' },
        { selector: '#sidebar', baslik: '13. Sol Menü', aciklama: 'Sol menüden Ana Sayfa ve PIN Değiştir sayfalarına hızlıca geçebilirsiniz.' }
    ];
    turlar['/daire/index'] = turlar['/daire'];
    turlar['/daire/pindegistir'] = [
        { selector: 'form', baslik: '1. Yeni PIN Belirleyin', aciklama: '4 haneli yeni giriş PIN kodunuzu girip kaydedebilirsiniz. PIN değiştiğinde güvenlik için eski otomatik giriş bağlantınız geçersiz olur.' }
    ];

    var aktifAdimlar = [];
    var aktifIndex = 0;

    function gorunurMu(el) {
        if (!el) return false;
        var rect = el.getBoundingClientRect();
        return rect.width > 0 && rect.height > 0 && window.getComputedStyle(el).display !== 'none' && window.getComputedStyle(el).visibility !== 'hidden';
    }

    function adimlariHazirla() {
        var path = (window.location.pathname || '/').toLowerCase().replace(/\/+$/, '') || '/';
        var adaylar = turlar[path];
        if (!adaylar && path.indexOf('/raporlar/') === 0) {
            adaylar = [
                { selector: 'form, select', baslik: '1. Rapor Filtreleri', aciklama: 'Raporlamak istediğiniz yıl, ay veya tarih aralığını buradan seçin.' },
                { selector: 'a[href*="PDF"], a[href*="Excel"], button[type="submit"]', baslik: '2. Rapor / PDF Çıktısı', aciklama: 'Raporu oluşturabilir, PDF veya Excel çıktısı alabilirsiniz.' },
                { selector: '.table, .card', baslik: '3. Rapor Sonuçları', aciklama: 'Hesaplanan mali veriler ve tablolar bu alanda görüntülenir.' }
            ];
        }
        if (!adaylar) {
            adaylar = [
                { selector: 'main form, main .card', baslik: '1. İşlem Alanı', aciklama: 'Bu ekrandaki formu veya filtreleri doldurarak işleminizi başlatabilirsiniz.' },
                { selector: 'main table', baslik: '2. Kayıt Listesi', aciklama: 'Yapılan kayıtlar ve işlemler tabloda listelenir.' },
                { selector: '#sidebar', baslik: '3. Menü Geçişi', aciklama: 'Diğer modüllere sol menüden hızlıca geçiş yapabilirsiniz.' }
            ];
        }

        var sonuc = [];
        for (var i = 0; i < adaylar.length; i++) {
            var item = adaylar[i];
            if (item.modalId) {
                if (document.getElementById(item.modalId)) {
                    sonuc.push(item);
                }
            } else {
                var el = document.querySelector(item.selector);
                if (gorunurMu(el)) {
                    sonuc.push(item);
                }
            }
        }
        if (sonuc.length === 0) {
            sonuc.push({
                selector: 'main',
                baslik: 'Sayfa Kullanımı',
                aciklama: 'Bu sayfadaki form ve liste alanlarını kullanarak işleminizi gerçekleştirebilirsiniz.'
            });
        }
        return sonuc;
    }

    function stilEkle() {
        if (document.getElementById('srTourStyle')) return;
        var s = document.createElement('style');
        s.id = 'srTourStyle';
        s.textContent =
            '.sr-backdrop{position:fixed;inset:0;z-index:99990;pointer-events:auto;}' +
            '.sr-spotlight{position:fixed;z-index:99991;border-radius:12px;box-shadow:0 0 0 9999px rgba(15,23,42,0.58),0 0 0 3px #4154f1;pointer-events:none;transition:all 0.25s ease;}' +
            '.sr-popover{position:fixed;z-index:99992;width:350px;max-width:calc(100vw - 24px);background:#ffffff;color:#1e293b;border:1px solid #e2e8f0;border-radius:16px;padding:18px 20px;box-shadow:0 20px 50px rgba(15,23,42,0.28);transition:top 0.25s ease,left 0.25s ease;}' +
            '.sr-pop-head{display:flex;justify-content:space-between;align-items:center;margin-bottom:8px;}' +
            '.sr-pop-badge{font-size:11.5px;font-weight:700;padding:3px 10px;border-radius:999px;background:#eef2ff;color:#4154f1;}' +
            '.sr-pop-close{background:none;border:none;font-size:18px;line-height:1;color:#64748b;cursor:pointer;padding:2px 6px;}' +
            '.sr-pop-title{font-size:16px;font-weight:700;margin:0 0 6px 0;}' +
            '.sr-pop-desc{font-size:13.5px;line-height:1.55;color:#475569;margin:0 0 16px 0;}' +
            '.sr-pop-foot{display:flex;justify-content:space-between;align-items:center;gap:8px;}' +
            '.sr-pop-btn{padding:7px 14px;border-radius:9px;font-size:13px;font-weight:600;cursor:pointer;border:1px solid #e2e8f0;background:#fff;color:#1e293b;}' +
            '.sr-pop-btn:disabled{opacity:0.45;cursor:not-allowed;}' +
            '.sr-pop-btn-primary{background:#4154f1;border-color:#4154f1;color:#fff;}' +
            'html.dark-mode .sr-spotlight{box-shadow:0 0 0 9999px rgba(0,0,0,0.68),0 0 0 3px var(--dm-primary);}' +
            'html.dark-mode .sr-popover{background:var(--dm-surface);color:var(--dm-text);border-color:var(--dm-border);}' +
            'html.dark-mode .sr-pop-badge{background:rgba(109,139,255,0.16);color:#8fa6ff;}' +
            'html.dark-mode .sr-pop-close,html.dark-mode .sr-pop-desc{color:var(--dm-muted);}' +
            'html.dark-mode .sr-pop-btn{background:var(--dm-surface-2);border-color:var(--dm-border);color:var(--dm-text);}' +
            'html.dark-mode .sr-pop-btn-primary{background:var(--dm-primary);border-color:var(--dm-primary);color:#fff;}';
        document.head.appendChild(s);
    }

    function konumlandir() {
        var spot = document.getElementById('srSpotlight');
        var pop = document.getElementById('srPopover');
        if (!spot || !pop || !aktifAdimlar[aktifIndex]) return;

        var el = document.querySelector(aktifAdimlar[aktifIndex].selector);
        if (!el) return;
        var rect = el.getBoundingClientRect();
        var pad = 6;

        spot.style.top = Math.max(4, rect.top - pad) + 'px';
        spot.style.left = Math.max(4, rect.left - pad) + 'px';
        spot.style.width = Math.min(window.innerWidth - 8, rect.width + pad * 2) + 'px';
        spot.style.height = Math.min(window.innerHeight - 8, rect.height + pad * 2) + 'px';

        var popRect = pop.getBoundingClientRect();
        var top = rect.bottom + 14;
        if (top + popRect.height > window.innerHeight - 12) {
            top = rect.top - popRect.height - 14;
        }
        if (top < 12) {
            top = Math.max(12, Math.min(window.innerHeight - popRect.height - 12, rect.top + 16));
        }

        var left = rect.left;
        if (left + popRect.width > window.innerWidth - 12) {
            left = window.innerWidth - popRect.width - 12;
        }
        if (left < 12) left = 12;

        pop.style.top = top + 'px';
        pop.style.left = left + 'px';
    }

    function adimGoster(index) {
        aktifIndex = index;
        var adim = aktifAdimlar[aktifIndex];

        if (acikModalId && acikModalId !== adim.modalId) {
            modalKapat(acikModalId);
            acikModalId = null;
        }

        var gecikme = 0;
        if (adim.modalId && acikModalId !== adim.modalId) {
            modalAc(adim.modalId);
            acikModalId = adim.modalId;
            gecikme = 320;
        }

        var pop = document.getElementById('srPopover');
        pop.querySelector('.sr-pop-badge').textContent = 'Adım ' + (aktifIndex + 1) + ' / ' + aktifAdimlar.length;
        pop.querySelector('.sr-pop-title').textContent = adim.baslik;
        pop.querySelector('.sr-pop-desc').textContent = adim.aciklama;

        var prevBtn = document.getElementById('srPrevBtn');
        var nextBtn = document.getElementById('srNextBtn');
        prevBtn.disabled = aktifIndex === 0;
        nextBtn.textContent = aktifIndex === aktifAdimlar.length - 1 ? 'Bitir ✓' : 'İleri →';

        setTimeout(function () {
            var el = document.querySelector(adim.selector);
            if (el) {
                el.scrollIntoView({ behavior: 'smooth', block: 'center' });
            }
            setTimeout(konumlandir, 160);
            konumlandir();
        }, gecikme);
    }

    function turuKapat() {
        tumRehberModallariniKapat();
        var ids = ['srBackdrop', 'srSpotlight', 'srPopover'];
        for (var i = 0; i < ids.length; i++) {
            var el = document.getElementById(ids[i]);
            if (el) el.remove();
        }
        window.removeEventListener('resize', konumlandir);
        window.removeEventListener('scroll', konumlandir, true);
        document.removeEventListener('keydown', tusKontrol);
    }

    function tusKontrol(e) {
        if (e.key === 'Escape') turuKapat();
        else if (e.key === 'ArrowRight') {
            if (aktifIndex < aktifAdimlar.length - 1) adimGoster(aktifIndex + 1);
            else turuKapat();
        } else if (e.key === 'ArrowLeft' && aktifIndex > 0) {
            adimGoster(aktifIndex - 1);
        }
    }

    function turuBaslat() {
        turuKapat();
        stilEkle();
        aktifAdimlar = adimlariHazirla();
        if (!aktifAdimlar.length) return;

        var backdrop = document.createElement('div');
        backdrop.id = 'srBackdrop';
        backdrop.className = 'sr-backdrop';
        backdrop.addEventListener('click', turuKapat);

        var spot = document.createElement('div');
        spot.id = 'srSpotlight';
        spot.className = 'sr-spotlight';

        var pop = document.createElement('div');
        pop.id = 'srPopover';
        pop.className = 'sr-popover';
        pop.innerHTML =
            '<div class="sr-pop-head">' +
                '<span class="sr-pop-badge"></span>' +
                '<button type="button" class="sr-pop-close" title="Kapat">&times;</button>' +
            '</div>' +
            '<h6 class="sr-pop-title"></h6>' +
            '<p class="sr-pop-desc"></p>' +
            '<div class="sr-pop-foot">' +
                '<button type="button" id="srPrevBtn" class="sr-pop-btn">← Geri</button>' +
                '<button type="button" id="srNextBtn" class="sr-pop-btn sr-pop-btn-primary">İleri →</button>' +
            '</div>';

        document.body.appendChild(backdrop);
        document.body.appendChild(spot);
        document.body.appendChild(pop);

        pop.querySelector('.sr-pop-close').addEventListener('click', turuKapat);
        document.getElementById('srPrevBtn').addEventListener('click', function () {
            if (aktifIndex > 0) adimGoster(aktifIndex - 1);
        });
        document.getElementById('srNextBtn').addEventListener('click', function () {
            if (aktifIndex < aktifAdimlar.length - 1) adimGoster(aktifIndex + 1);
            else turuKapat();
        });

        window.addEventListener('resize', konumlandir);
        window.addEventListener('scroll', konumlandir, true);
        document.addEventListener('keydown', tusKontrol);

        adimGoster(0);
    }

    document.addEventListener('DOMContentLoaded', function () {
        var btn = document.getElementById('btnSayfaRehberi');
        if (btn) {
            btn.addEventListener('click', turuBaslat);
        }
    });
})();
