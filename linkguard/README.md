# LinkGuard Lab

Türkçe arayüzlü, istemci tarafında çalışan URL risk işareti kontrolü. Bir cybersecurity awareness mini projesi olarak hazırlanmıştır.

## Çalıştırma

`index.html` dosyasını tarayıcıda aç. Derleme veya bağımlılık gerekmez.

## Neleri kontrol eder?

- HTTPS kullanımı
- IP adresiyle erişim
- Punycode alan adları
- Alışılmadık alt alan adı ve URL uzunluğu
- Alan adında `@` / kullanıcı bilgisi
- Sosyal mühendislikte sık görülen bazı kelimeler

## Sınırlar

Bu araç zararlı yazılım taramaz, alan adını internette sorgulamaz ve güvenlik garantisi vermez. Heuristik eğitim demosudur. Analiz tarayıcı içinde yapılır; girilen URL başka bir yere gönderilmez.

## Yol haritası

- [ ] Birim testleri ekle
- [ ] Alan adı benzerliği kontrollerini geliştir
- [ ] İngilizce arayüz ekle
- [ ] GitHub Pages üzerinde yayımla
- [ ] Katkı rehberi ve örnek ekran görüntüsü ekle

## Lisans

MIT
