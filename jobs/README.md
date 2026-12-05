# SolidWorks MCP İş Klasörü (`jobs/`)

Bu klasör, başka bir AI aracına git-gel yapmadan doğrudan analiz → plan → SolidWorks uygulaması yürütmek için kullanılır.

## Klasör Kullanımı

- **`parcadan_teknik_resim\`**
  3B parça dosyalarını (`.SLDPRT`, `.STEP`, `.STP`, `.IGES`) buraya yapıştır ve sohbete dosya yolunu veya dosya adını yaz.
  - Ajan parçayı SolidWorks'te açar, tüm açılardan ekran görüntüsü + geometrik analiz alır, teknik resim planını çıkarıp onayını aldıktan sonra teknik resmi oluşturur.

- **`teknik_resimden_parca\`**
  Teknik resim dosyalarını (`.PDF`, `.PNG`, `.JPG`, `.JPEG`, `.WEBP`) buraya yapıştır ve sohbete dosya yolunu veya dosya adını yaz.
  - Ajan teknik resmi detaylı okur, parçayı çizmeden önce kendi **Ölçü & Unsur Tablosu + Modelleme Planı**nı yazar, onayını aldıktan sonra 3B parçayı SolidWorks'te adım adım modeller.

- **`_analiz\`**
  Her parça için oluşturulan çok açılı ekran görüntüleri, analiz/plan raporları (`.md`) ve görsel doğrulama çıktıları burada saklanır.
