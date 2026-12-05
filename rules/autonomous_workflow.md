# Otonom Dosya-Tabanlı Mühendislik Akışı (`jobs/`)

Bu belge, kullanıcının `jobs/` klasörüne bıraktığı bir 3B CAD dosyasını veya teknik resim dosyasını başka bir AI'dan prompt almadan uçtan uca analiz etme, kendi mühendislik planını/prompt'unu yazma ve onay sonrası SolidWorks üzerinde uygulama prosedürünü tanımlar.

---

## Klasör Yapısı ve Mod Algılama

- `jobs/parcadan_teknik_resim/` (`.SLDPRT`, `.STEP`, `.STP`, `.IGES`, `.IGS`) → **Mod A: 3B Parça → Teknik Resim**
- `jobs/teknik_resimden_parca/` (`.PDF`, `.PNG`, `.JPG`, `.JPEG`, `.WEBP`) → **Mod B: Teknik Resim → 3B Parça**
- `jobs/_analiz/<parca_adi>/` → Tüm ekran görüntüleri, yüksek çözünürlüklü PDF sayfaları ve analiz/plan raporları bu klasörde saklanır.

Kullanıcı sadece dosya adını verirse ilgili alt klasörde arayıp tam yolu otomatik çöz.

---

## Mod A: 3B Parça → Teknik Resim (Çok Açılı Görsel + Geometrik Analiz)

Kullanıcı `jobs\parcadan_teknik_resim\` içindeki bir dosya yolunu verdiğinde **çizime hemen geçme**; önce aşağıdaki 4 adımı eksiksiz uygula:

### Adım A1 — Kural Okuma ve Parçayı Açma
1. `sw_get_drawing_rules` ile `rules/drawing_rules.md` kurallarını oku.
2. `sw_open_doc` ile parçayı SolidWorks'te canlı aç (kullanıcı ekranda izleyebilmeli).
3. `sw_inspect_part` ile parça geometrisini, bounding box ölçülerini, eksen/silindir/delik topolojisini, gövde sayısını ve hacmini al.

### Adım A2 — Çok Açılı Görsel Tarama (Zorunlu)
1. `jobs/_analiz/<parca_adi>/views/` klasörü altına `sw_capture_viewport` ile parçanın tüm temel açılarından ekran görüntülerini kaydet:
   - `01_isometric.png` (`Isometric`)
   - `02_front.png` (`Front`)
   - `03_back.png` (`Back`)
   - `04_top.png` (`Top`)
   - `05_bottom.png` (`Bottom`)
   - `06_right.png` (`Right`)
   - `07_left.png` (`Left`)
2. Her bir görüntüyü `read_file` ile görsel olarak incele:
   - İç boşluk, delik, kademe, kama kanalı, fatura, pah, radyüs, simetri ekseni ve kritik yüzeyleri tespit et.
   - `sw_inspect_part` verisiyle görselleri çapraz kontrol et.

### Adım A3 — Teknik Resim Analiz & Plan Raporu Üretme
1. `jobs/_analiz/<parca_adi>/teknik_resim_plani.md` dosyasını oluştur. Raporda mutlaka şu başlıklar olsun:
   - **Parça Özeti ve Sınıfı:** (`shaft`, `prismatic`, `flange_body`, `sheet_metal` vb.), genel zarf ölçüleri (`X × Y × Z`), hacim/malzeme.
   - **Görünüş ve Kesit Stratejisi:** `drawing_rules.md` kurallarına uygun önerilen görünüşler, ölçek, kesit (ör. millerde dairesel yan görünüşten merkez kesit → boylamasına tam kesit `KESİT A-A`, izometrik yok) ve detay görünüş ihtiyacı.
   - **Kritik Ölçü ve Unsur Listesi:** Çaplar, kademe boyları, delik/diş/kama detayları, radyüs ve pahlar.
   - **Kullanıcıya Sorulacak Eksik İmalat Bilgileri:** Üretim yöntemi (CNC freze, torna, taşlama, sac), kritik geçme toleransları (`H6/H7/h6/k6`), yüzey pürüzlülüğü (`Ra`), malzeme/ısıl işlem ve özel not gereksinimi.
2. Raporun kısa ve net özetini kullanıcıya sun, sorularını sor ve **onay almadan teknik resim oluşturmaya başlama**.

### Adım A4 — Sakin & Tane Tane Teknik Resim Üretimi ve Aynı Sayfada QA Döngüsü
- Onay ve imalat yanıtları geldikten sonra `rules\drawing_rules.md` kurallarına birebir uyarak `sw_drawing_*` araçlarıyla teknik resmi oluştur.
- **Otomatik Ölçü Yığma Yapma:** Görünüşleri yerleştirdikten sonra `sw_drawing_auto_dimension` çağırma; bunun yerine her görünüşü `sw_drawing_inspect_view` ile inceleyip yalnızca gerekli imalat ölçülerini çakışmasız ve tekrarsız koordinatlara `sw_drawing_add_dimension` ile **tane tane, sakin** ekle.
- `sw_drawing_export` ile 200 DPI PNG önizleme al, `read_file` ile **Usta Gözüyle QA Denetimi** yap. Düzeltme gerekiyorsa **asla yeni teknik resim (`sw_drawing_create_sheet`) açmadan aynı açık `.SLDDRW` belgesi üzerinde** uygula:
  1. **Eksik ölçü** varsa (`X/Y/Z` zarf, delik çapı/eksen mesafesi, flanş boyu, sac büküm notu) → `sw_drawing_inspect_view` + `sw_drawing_add_dimension` / `sw_drawing_add_note` ile nokta atışı ekle.
  2. **Tekrarlı veya gereksiz kalabalık ölçü** varsa → `sw_drawing_delete_annotation` ile sil.
  3. **Çakışan veya görünüş üstünden geçen ölçü oku** varsa → `sw_drawing_move_annotation` ile temizce kaydır.
- En fazla 2 QA turunda tekrar `sw_drawing_export` alıp son 200 DPI PNG'yi görsel olarak onayla.

---

## Mod B: Teknik Resim (PDF / Görsel) → 3B Parça (Kendi Prompt & Planını Yazma)

Kullanıcı `jobs\teknik_resimden_parca\` içindeki bir PDF veya görsel yolunu verdiğinde **3B çizime hemen geçme**; önce aşağıdaki 4 adımı uygula:

### Adım B1 — Derin Teknik Resim Okuma
1. `rules/modeling_rules.md` dosyasını oku.
2. Dosya görsel ise doğrudan `read_file` ile incele.
3. Dosya `.PDF` ise önce `read_file` ile incele; yazılar/ölçüler küçük veya çizim çok yoğunsa Python (`pypdfium2` / `fitz` / `pdf2image` mevcut olana göre) ile 250-300 DPI PNG'ye çevirip `jobs/_analiz/<parca_adi>/pages/` altına kaydet ve gerekirse kritik bölgeleri kırpıp büyüterek `read_file` ile tek tek doğrula. **Hiçbir ölçüyü tahmin etme.**

### Adım B2 — Kendi Mühendislik Prompt'unu ve Modelleme Planını Yazma
`jobs/_analiz/<parca_adi>/modelleme_plani.md` dosyasını oluştur. Bu dosya, dışarıdan başka bir AI'dan alınacak prompt'un yerini alır ve şu bölümleri eksiksiz içerir:
1. **Parça Tanımı ve Koordinat Sistemi:** Orijin nerede olacak, hangi ana eksen hangi düzlemde (`Front`, `Top`, `Right`) başlayacak.
2. **Ölçü & Unsur Tablosu:** Teknik resimden okunan tüm ölçüler (ana zarf, kademeler, delikler, dişler, kama kanalları, oluklar, pahlar, radyüsler, malzeme).
3. **Eksik / Belirsiz Noktalar:** Görünmeyen derinlik, belirtilmemiş radyüs/pah, tolerans ortalaması, malzeme gibi netleştirilmesi gereken maddeler (varsa kısa sorular).
4. **Adım Adım SolidWorks Modelleme Planı (MCP Uygulama Sırası):**
   - Her unsur için: düzlem, sketch geometrisi, parametrik ölçüler (`sw_sketch_dimension`) ve ilişkiler (`sw_sketch_relation`), katı komutu (`sw_extrude_boss`, `sw_revolve_boss`, `sw_extrude_cut`, `sw_fillet`, `sw_chamfer`) ve beklenen sonuç.
   - Kontrol noktaları: Ana gövde sonrası, kesikler/delikler sonrası, son radyüs/pah sonrası `sw_capture_viewport`.

### Adım B3 — Kullanıcı Onayı
- Planın ve **Ölçü & Unsur Tablosu**nun temiz bir özetini kullanıcıya sun.
- Belirsiz bir ölçü varsa sorularını sor.
- **Kullanıcı onayı gelmeden `sw_new_part` veya çizim araçlarını çalıştırma.**

### Adım B4 — Adım Adım Parametrik 3B Modelleme ve Doğrulama
1. Onay sonrası `modelleme_plani.md` sırasına sadık kalarak SolidWorks'te canlı modelle.
2. Her katı unsurdan sonra `error_code == 0`, `body_count` ve `volume_delta_mm3` kontrolü yap; hata varsa `sw_undo` ile geri al.
3. Her kontrol noktasında `sw_capture_viewport` ile `jobs\_analiz\<parca_adi>\checkpoints\` altına görüntü alıp `read_file` ile orijinal teknik resimle görsel olarak karşılaştır; uyuşmayan detay varsa düzeltmeden ilerleme.
4. İş bitince parçayı `sw_save_doc` ile kaydet ve son görsel özeti paylaş.
