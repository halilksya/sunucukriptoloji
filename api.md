# CryptoRelayServer API

- **Adres:** `http://<sunucu-ip>:5050` (kayıt ve giriş hariç her şey)
- **Güvenli adres:** `https://<sunucu-ip>:5051` (sadece kayıt ve giriş)
- **Web arayüzü:** `http://<sunucu-ip>:5050` (ayrıntılar en altta)
- **Swagger:** `http://<sunucu-ip>:5050/swagger` ve `https://<sunucu-ip>:5051/swagger`

## Genel kurallar

- Gövdeler JSON, alan adları camelCase (`recipientId`, `cipherText`).
- Enum değerleri küçük harf: `insecure`, `secure`, `rsa`, `dh`, `ecc`, `kyber`, `text`, `file`, `pending`, `delivered`, `acknowledged`.
- `cipherText` gibi ikili veriler JSON'da Base64 olarak gider.
- Hatalar düz metin (Türkçe) olarak döner: `400` geçersiz istek, `401` token yok ya da geçersiz, `403` yetkisiz istemci, `404` bulunamadı, `409` sıra hatası (inbox/dosya indirmede anahtar yok ya da inbox çekilmeden ACK gönderildi).

## Kimlik doğrulama

Kayıt ve giriş dışındaki bütün istekler şu başlığı taşımalıdır:

```
Authorization: Bearer <token>
```

Token, girişte döner. Kimlik bu token'dan alınır, isteklerde gönderen ya da istemci adı gönderilmez. Sadece alıcı, `recipientId` alanında kullanıcı adıyla belirtilir.

- Kayıt ve giriş sadece HTTPS (5051) üzerinden kabul edilir, HTTP'den gelirse `403` döner. Sunucu geliştirme sertifikası kullandığı için istemcide sertifika güveni ayarlanmalıdır.
- Bir hesabın aynı anda tek oturumu olur: yeni giriş, eski token'ı geçersiz kılar.
- Çıkış yapınca token geçersiz olur ve oturum (mod ve AES anahtarı) silinir. Okunmamış mesajlar silinmez, tekrar girişte inbox'ta bulunur.
- Hesaplar sunucunun belleğinde tutulur, sunucu yeniden başlayınca silinir.
- Token HTTP üzerinden gittiği için Wireshark'ta görünür.

## Güvenli modda şifreli veri biçimi

```
şifreli veri = IV (16 byte) || AES-128-CBC şifreli metin (PKCS7)
```

Şifrelerken rastgele 16 byte IV üretilir ve başa eklenir. Çözerken ilk 16 byte IV olarak alınır. Gönderirken istemci kendi anahtarıyla şifreler, alırken yine kendi anahtarıyla çözer.

Güvenli bir istemci, sunucu onun AES anahtarını alana kadar mesaj gönderemez ve alamaz.

## Kullanım sırası

1. Bir kez kayıt ol (`register`, HTTPS).
2. Giriş yap (`login`, HTTPS) ve dönen token'ı sakla.
3. `connect` ile mod seç.
4. Güvenli moddaysan anahtar değişimini tamamla. (Anahtar değişimi endpoint'leri henüz eklenmedi.)
5. Metin ya da PDF gönder.
6. Alıcı `inbox`'ı düzenli aralıklarla (1–2 sn) sorgular. Dosya mesajı varsa `file` ile indirir.
7. Alıcı her mesaj için `ack` gönderir.
8. Gönderen, mesajın durumunu `GET /api/messages/{id}` ile takip eder.
9. İşin bitince ya da hesap değiştirmek için `logout` yap.

## Endpoint'ler

### `POST /api/auth/register` (HTTPS)

```json
{ "username": "A", "password": "sifre123" }
```

Kullanıcı adı 1–32 karakter, şifre en az 6 karakter olmalıdır. Kullanıcı adı alınmışsa `409` döner.

### `POST /api/auth/login` (HTTPS)

```json
{ "username": "A", "password": "sifre123" }
```

Yanıt:

```json
{ "username": "A", "token": "<token>" }
```

Kullanıcı adı veya şifre hatalıysa `401` döner.

### `POST /api/auth/logout`

Gövdesi yoktur, token başlıktan alınır.

### `POST /api/session/connect`

```json
{ "mode": "secure", "method": "rsa" }
```

Güvensiz modda `method` gönderilmez. Güvenli modda zorunludur.

Tekrar `connect` çağırmak önceki oturumu ve anahtarı siler, güvenli modda anahtar değişimi yeniden yapılmalıdır.

### `POST /api/messages/text`

Güvensiz:

```json
{ "recipientId": "B", "text": "Merhaba" }
```

Güvenli:

```json
{ "recipientId": "B", "cipherText": "<Base64>" }
```

Yanıt olarak dönen `messageId` saklanmalıdır.

### `POST /api/messages/file`

`multipart/form-data` ile gönderilir. Alanlar: `recipientId` ve `file`. Güvenli modda `file` alanına PDF'in şifreli hali konur.

```bash
curl -X POST http://<sunucu-ip>:5050/api/messages/file \
  -H "Authorization: Bearer <token>" \
  -F recipientId=B -F "file=@notlar.pdf"
```

### `GET /api/messages/inbox`

Token sahibinin bekleyen mesajlarını döner. Her mesaj sadece bir kez gelir.

```json
[
  { 
    "messageId": "...", 
    "senderId": "A", 
    "kind": "text", 
    "encrypted": true, 
    "text": null, 
    "cipherText": "<Base64>" 
  },

  { 
    "messageId": "...", 
    "senderId": "A", 
    "kind": "file", 
    "encrypted": true, 
    "fileName": "notlar.pdf" 
  }
]
```

`encrypted: true` ise metin `cipherText` alanında gelir ve istemcinin kendi anahtarıyla çözülür.

### `GET /api/messages/{messageId}/file`

PDF'i indirir. Sadece alıcı indirebilir. Güvensiz modda ham PDF, güvenli modda şifreli veri döner.

### `POST /api/messages/{messageId}/ack`

Teslim onayı. Sadece alıcı gönderebilir ve sadece mesaj inbox'tan alındıktan sonra gönderilebilir.

### `GET /api/messages/{messageId}`

Mesajın durumu: `pending` → `delivered` → `acknowledged`. Sadece gönderen ya da alıcı sorgulayabilir.

### `GET /api/session` ve `GET /api/health`

Bağlı istemcilerin listesi ve sunucu kontrolü. Test içindir. `health` token istemez.

## Web arayüzü

Sunucu çalışınca `http://<sunucu-ip>:5050` adresinden açılır, dosyaları `wwwroot` klasöründedir. Ayrı bir kurulum ya da derleme gerektirmez.

- Kayıt ve giriş HTTPS (5051) üzerinden yapılır. Geliştirme sertifikası kullanıldığı için her tarayıcıda bir kez ilk kayıt ya da giriş denemesinde çıkan **Sertifikayı onayla** bağlantısına girilip uyarı onaylanmalıdır.
- Güvenli modda RSA ve Diffie-Hellman kullanılabilir. Şifreleme tarayıcıda `wwwroot/lib` içindeki node-forge kütüphanesiyle yapılır.
- Metin mesajı ekrana gelince, PDF ise indirilince `ack` gönderilir.
- Oturum ve mesajlar tarayıcı sekmesinde saklanır. Aynı bilgisayarda iki hesabı denemek için iki ayrı sekme açılabilir.
