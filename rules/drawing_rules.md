# SolidWorks Üretime Hazır Teknik Resim Kuralları (TS / ISO Altın Standart)

Bu kural tabanı, kullanıcının verdiği gerçek imalat teknik resim örneklerinden (kademeli/içi delikli mil, flanşlı gövde ve krank mili) çıkarılmış olup Faz 3 `DrawingOps.cs` motoru ve görsel doğrulama (Vision Self-Check) döngüsünün temelini oluşturur.

---

## 1. Parça Tipine Göre Görünüş Mimarisi

### A. Mil / Silindirik / Tornalık Parçalar (`cylindrical`)
- **Ana Görünüş Yönü:** Her zaman **yatay eksenli** (torna aynasına bağlanma konumu). Uçtan uca eksen çizgisi (`Centerline`) zorunludur.
- **Boylamasına Tam Kesit Kuralı (Zorunlu Mühendislik Pratiği):** Millerde kesit, milin içinin dolu mu yoksa içi boş/delikli mi olduğunu net göstermek için alınır. Bunun için kesit çizgisi **dairesel yan görünüşten (`*Right` veya `*Left` — hangisi eksene dik dairesel profili veriyorsa)** tam merkezden dikey olarak atılır; böylece **ön (`Front`) görünüş boylamasına tam kesitli (`KESİT A-A`)** ve taramalı olarak çıkar. Bu şekilde **yalnızca 1 adet** boylamasına kesit alınır (ikinci bir boylamasına kesit açılmaz).
- **Kama Kanalı / Yandan Delik / Anahtar Ağzı Varsa:** Kama kanalının/anahtar ağzının boyu ve eksenel konumu ana görünüşte; genişliği ve derinliği ise yalnızca gerekirse ilgili bölgeden alınan **enine kesit görünüşünde** (`KESİT B-B`) gösterilir (gereksiz tam 3. görünüş koyulmaz).
- **Punta Deliği (`TS 2145 A4x8,5` / `ISO 6411`) & Küçük Kanal / Boşaltmalar:** Mil ucunda **kısmi (bölgesel) kesit** + **büyütülmüş detay görünüşü** (`DETAY A ÖLÇEK 2:1`, `DETAY X ÖLÇEK 5:1`) ile gösterilir.
- **Segman Kanalları & Pahlar:** Segman kanalı kademeden mesafesi + `"Segman kanalı"` notuyla; mil pahları `1,5x45°`, `2x45°` biçiminde; kademe radyüsleri `R1`, `R2`, `R15` biçiminde verilir.
- **Uzun Millerde ($L/D \ge 4$):** Gerekirse **Kırılmış Görünüş (*Broken View*)** uygulanır.
- **İzometrik (Millerde Eklenmez):** Silindirik/mil parçalarında dairesel yan görünüş + boylamasına tam kesit (`KESİT A-A`) verildiğinde **izometrik görünüş eklenmez**.
- **İmalat Notları:** **Orta alt** bölgede yer alır.
- **Tablolar:** Kullanıcı açıkça istemedikçe ekstra tablo (tolerans/revizyon tablosu vb.) eklenmez.

### B. Flanşlı / Gövde / Dairesel Delik Desenli Parçalar (`flange_body`)
- **Sol Görünüş (Ön):** Delik eksen dairesi (BCD, teorik tam ölçü kutulu `Ø80`), merkez işaretleri, kulak radyüsleri (`R11`, `R12`) ve tam ortadan geçen kesit düzlemi (`C-C`).
- **Orta Görünüş (Tam Kesit `KESİT C-C`):** Tüm iç/dış çaplar (`Ø64k6`, `Ø50H6`, `M8`) ve kademe boyları (`12`, `30`, `54`) burada verilir.
- **İzometrik Görünüş:** Sağ alt boşlukta, belirgin ve büyük ölçekte, her zaman **Shaded With Edges** ve **ölçüsüz**.
- **İmalat Notları:** Orta alt bölgede. Kullanıcı istemedikçe ekstra tablo eklenmez.

### C. Prizmatik / CNC Freze Parçaları (`prismatic`)
- **ISO Birinci Bölge (4 Bölge Düzeni):**
  - **Sol Üst:** Ana Ön Görünüş (en karakteristik profil, radyüs/slot/açı ve ana boy-yükseklikler).
  - **Sağ Üst:** Sol Yan Görünüş **veya** iç delik/kademe/kaburga varsa doğrudan **Tam Kesit Görünüşü** (`KESİT A-A`, `KESİT C-C`) — gereksiz fazladan 4. ortografik görünüş açılmaz.
  - **Sol Alt:** Üst Görünüş (montaj delikleri, havşa çapları, delik eksen mesafeleri ve taban genişlikleri).
  - **Sağ Alt:** Her zaman **Shaded With Edges** ve **ölçüsüz İzometrik**.
- **Görünüm Modu Kuralı:**
  - Kesit alınmayan ortografik görünüşlerde delik/kanalların okunması için **Hidden Lines Visible** (gizli çizgiler görünür) + merkez işaretleri ve eksen çizgileri.
  - Kesit görünüşlerinde (`KESİT A-A`, `KESİT C-C`) **Hidden Lines Removed** + temiz tarama.
- **Ölçü Dağıtımı (Tekrar SIFIR):**
  - Ön görünüş: ana boy/yükseklik merdiveni, radyüsler, açılar, slotlar.
  - Sağ üst (Yan / Kesit): derinlik/kalınlıklar ve kesilen delik çapları.
  - Sol alt (Üst): montaj delik eksen mesafesi, havşa/delik çapları ve genişlikler.

### D. Sac Metal Parçalar (`sheet_metal`) & Lazer Kesim `.DXF` Standardı
*(12 gerçek sac metal teknik resmi + 12 lazer DXF üretim dosyasından doğrulanmıştır)*
- **Bükülmüş (Formed) Görünüşler (`2–3` görünüş):**
  - Bükülmüş haldeki dış zarf ölçüleri (`L × W × H`), flanş yükseklikleri (`20`, `17`, `62`), büküm açıları (`135°`, `138°`) ve sac kalınlığı (`0,8*`, `1,2*`, `2*` — referans `*` ile).
  - Küçük flanş / kenar bükümleri için gerektiğinde **Kesit (`KESİT A-A`)** veya **Detay (`DETAY C`)** görünüşü.
- **Açınım Görünüşü (*Flat Pattern* — Her Sac Metalde ZORUNLU):**
  - **Üst Başlık:** Açınım sembolü ile **`R=<iç radyüs> K=<K-faktörü>`** (ör. `R=1,2 K=0,47`, `R=2,4 K=0,47`).
  - **Büküm Çizgileri & Büküm Notları:** Her büküm hattında yön + açı + iç radyüs (`Up 90° R 1.2` / `Down 90° R 2.4` veya `YUKARI 90° R1,2` / `AŞAĞI 90° R2,4`).
  - **Açınım Dış Zarfı:** Lazer kesim toplam en × boy (`925,7 × 200`, `176 × 90`, `809* × 613*`).
  - **Abkant & Delik Ölçüleri:** Kenardan büküm çizgilerine abkant dayama mesafeleri (`**`), delik grupları (`4 x Ø7,1`, `2 x Ø10,5`) ve merkez işaretleri.
- **İzometrik Görünüş:** Sağ alt boşlukta, belirgin ölçekte, her zaman **Gölgeli ve Kenarlı (`Shaded With Edges`)** ve **ölçüsüz**.
- **Ayna (Sağ/Sol) Parçalar:** Simetrik `-01` versiyonu varsa aynı A3 sayfada dikey kesikli çizgiyle ayrılıp ayna görünüşü + izometriği eklenir.
- **Sac Metal İmalat Notları Bloğu (Orta Alt):**
  1. `* Referans ölçüler`
  2. `** Kalıp / abkant ölçüsü`
  3. `Dosya: <ParçaAdı>_s<kalınlık>.dxf`
  4. `Genel Tolerans: DIN ISO 2768 - m`
  5. `İç büküm R = <...>, K-Faktörü = <0,47>`
  6. `Keskin kenarları kırınız / çapak alınız 0,1..0,3 mm`
  7. `Tüm ölçüler mm cinsindendir`
  8. Malzeme, sac kalınlığı ve kaplama/boya (çizim öncesi kullanıcıya sorulur: ör. `DKP 2,0 mm`, `RAL 9016` / ham / galvaniz).
- **Lazer Kesim `.DXF` Kuralları:**
  - Ölçek kesinlikle **1:1 gerçek açınım (`mm`)**.
  - Yalnızca **`Layer 0`** üzerinde saf kesim geometrisi (`LINE`, `ARC`, `CIRCLE` / `LWPOLYLINE`).
  - **SIFIR metin, SIFIR ölçü, SIFIR antet, SIFIR büküm çizgisi** (lazer kafası büküm hattını kesmesin diye).
  - Format: AutoCAD 2000 DXF (`AC1015`).

---

## 2. Sayfa Şablonu Kuralı (Sabit: Tablosuz Ham Yatay A3 — Format Asla Bozulmaz)
- **A3 Formatı Sabittir:** Kullanıcı açıkça başka bir boyut istemedikçe sayfa formatı **asla bozulmaz**; parça ne kadar büyük veya küçük olursa olsun her zaman **Yatay A3 (`420 × 297 mm`)** kullanılır, görünüşler **standart ISO ölçeğiyle oynanarak** (`2:1`, `1:1`, `1:2`, `1:2.5`, `1:5`, `1:10`...) A3 sayfaya temizce oturtulur.
- **Tablosuz / Antetsiz Ham Sayfa Kuralı:** Kullanıcı açıkça antet/tablo istemedikçe `Custom sheet size: 420 × 297 mm` (`swDwgPapersUserDefined` + `swDwgTemplateNone`, `show_title_block=False`) ile tamamen temiz, tablosuz ham sayfa açılır. Yalnızca kullanıcı açıkça istediğinde ISO antet şablonu (`show_title_block=True`) kullanılır.

---

## 3. Usta Odaklı Ölçülendirme Hiyerarşisi (Altın Kurallar)

0. **Sakin ve Tane Tane Ölçülendirme Kuralı (Otomatik Yığma Yasak):**
   - Görünüşler eklendikten sonra tüm model/sketch ölçülerini rastgele yığan `sw_drawing_auto_dimension` varsayılan olarak **KULLANILMAZ**.
   - Bunun yerine her ortografik/kesit görünüşü `sw_drawing_inspect_view` ile taranır; her görünüşün görevi bellidir (tekrar SIFIR) ve yalnızca imalat için gerekli ölçüler `sw_drawing_add_dimension` ile, görünüş dışındaki temiz `(text_x_mm, text_y_mm)` koordinatlarına **tane tane, sakin ve çakışmasız** yerleştirilir.
1. **Katmanlı (Merdiven) Boy Ölçülendirmesi — Sıfır Kesişim:**
   - 1. (en iç) katman: Küçük kademe, kanal, diş ve pah boyları (`18`, `8`, `15`, `2`).
   - 2. katman: Ana bölüm uzunlukları (`68`, `44`, `16`, `52`).
   - 3. (en dış) katman: **Toplam boy** (`180`, `135`, `54`).
   - Ölçü çizgileri birbirini veya parça konturunu asla kesmez; çerçeve/antet dışına taşmaz.
2. **İzometrik Görünüş Kuralı:**
   - **Millerde (`cylindrical`):** İzometrik görünüş zorunlu değildir; referans çizimlere uyularak genellikle eklenmez.
   - **Genel parçalarda (`prismatic`, `flange_body`, `sheet_metal`):** **Sağ alt** boşlukta, belirgin/büyük ölçekte (sayfayı sıkıştırmadan ve yazılara binmeden), her zaman **Shaded With Edges** (`SetDisplayMode4(false, 3, false, true)`) ve **ölçüsüz** (en son eklenir).
   - **İmalat Notları:** **Orta alt** bölgede yer alır; kullanıcı istemedikçe ekstra tablo eklenmez.
3. **Etiket ve Başlık Formatı (Türkçe ISO):**
   - Kesit görünüşleri: `KESİT A-A`, `KESİT B-B ÖLÇEK 1:1`
   - Detay görünüşleri: `DETAY X ÖLÇEK 5:1`
4. **Üretim Kalitesi, Tolerans ve Yüzey Pürüzlülüğü:**
   - Çizime başlamadan önce kullanıcıya sorulur: *Üretim yöntemi (torna/CNC/taşlama/sac)? Kritik geçme toleransları (`H6`, `H7`, `h6`, `k6`)? GD&T (eşmerkezlilik, salgılık, diklik)? Genel yüzey pürüzlülüğü (`Ra 3,2` / taşlanan yüzeyler `Ra 0,8`)?*
   - Kritik geçme ölçüleri varsa **Tolerans Tablosu (`ÖLÇÜ | EBÖ | EKÖ`)** ve alt boşlukta net Türkçe imalat notları eklenir.

---

## 4. Kontrol Noktalı Görsel Doğrulama & "Aynı Sayfada Yerinde Revizyon" QA Döngüsü
- **Yeni Teknik Resim Açma Yasak:** Görsel kontrol sonrası ölçü, konum veya not düzeltmesi gerektiğinde **asla yeniden `sw_drawing_create_sheet` ile ikinci bir teknik resim açılmaz**. Tüm düzeltmeler aynı açık `.SLDDRW` belgesi üzerinde yerinde yapılır.
1. **Kontrol 1 (Yerleşim):** Görünüşler, kesitler ve detay görünüşü sayfaya dengeli oturdu mu? İzometrik **Shaded With Edges** ve makul boyutta mı?
2. **Kontrol 2 (Kararınca Ölçü — Eksik & Fazla Denetimi):** 200 DPI PNG önizleme üzerine imalatçı/usta gözüyle 2 soruluk QA taraması yap:
   - **Eksik Ölçü Taraması:** `X × Y × Z` dış zarf ölçüleri eksiksiz mi? Montaj delik çapları (`N x Ø...`), delik eksen mesafeleri, flanş/kademe boyları ve sac parçalarda büküm yönü/açısı (`Up/Down 90° R...` veya `BUKUM 90° R...`) + sac kalınlığı var mı? Eksik varsa aynı sayfada `sw_drawing_inspect_view` + `sw_drawing_add_dimension` / `sw_drawing_add_note` ile yalnızca eksik ölçüyü nokta atışı ekle.
   - **Fazla / Tekrar / Çakışma Taraması:** Başka görünüşte zaten verilmiş ölçü tekrar mı edilmiş? Ölçü oku görünüşün üstünden mi geçiyor? Fazlaysa aynı sayfada `sw_drawing_delete_annotation` ile sil, çakışıyorsa `sw_drawing_move_annotation` ile kaydır.
   - Bu döngüyü en fazla **2 tur** çalıştırıp son 200 DPI PNG ile doğrula.
3. **Kontrol 3 (Antet & Notlar):** Kullanıcı antet/not istediyse parça adı, malzeme, kütle, ölçek ve imalat notları eksiksiz ve taşmıyor mu?
