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
- Bir hesabın aynı anda tek oturumu olur: yeni giriş, eski token'ı geçersiz kılar ve oturumu (mod ve AES anahtarı) siler. Girişten sonra yeniden `connect` yapılmalıdır.
- Çıkış yapınca token geçersiz olur ve oturum (mod ve AES anahtarı) silinir. Okunmamış mesajlar silinmez, tekrar girişte inbox'ta bulunur.
- Hesaplar sunucunun belleğinde tutulur, sunucu yeniden başlayınca silinir.
- Güvensiz modda ve anahtar değişimi tamamlanana kadar token Wireshark'ta görünür. Sonrasında şifreli gönderilir.

### Güvenli modda şifreli token

`complete` başarılı olduktan sonra `Bearer` başlığı `401` alır. Bütün istekler (`logout` ve yeniden `connect` dahil) şu başlığı taşımalıdır:

```
Authorization: Encrypted <kullanıcı adı>:<Base64 şifreli veri>
```

- Kullanıcı adı URL kodlanır.
- Şifrelenen metin `<token>:<sayaç>` biçimindedir. Oturumun AES anahtarıyla, aşağıdaki şifreli veri biçiminde şifrelenir.
- Sayaç, her anahtar değişiminden sonra 1'den başlar ve her istekte artar. Sunucu, son kabul ettiği sayaçtan büyük olmayan isteği `401` ile reddeder.
- Aynı anda giden istekler sunucuya farklı sırayla varabilir. Bu yüzden istekler sırayla gönderilmeli ya da `401` alınca yeni bir sayaçla bir kez daha denenmelidir.
- Yeniden `connect` yapılınca anahtar silinir, yeni anahtar değişimi bitene kadar tekrar `Bearer` kullanılır.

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
4. Güvenli moddaysan anahtar değişimini tamamla (`init`, ardından `complete`). Bundan sonra token'ı şifreli gönder.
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

Gövdesi yoktur, kullanıcı başlıktaki token'dan belirlenir.

### `POST /api/session/connect`

```json
{ "mode": "secure", "method": "rsa" }
```

Güvensiz modda `method` gönderilmez. Güvenli modda zorunludur.

Tekrar `connect` çağırmak önceki oturumu ve anahtarı siler, güvenli modda anahtar değişimi yeniden yapılmalıdır.

### `POST /api/key-exchange/init`

Gövdesi yoktur. Yöntem, `connect`'te seçilen yöntemdir. Sadece güvenli modda çağrılabilir.

```json
{ "method": "rsa", "serverPublicData": "<Base64>", "keyGenerationMilliseconds": 12.34 }
```

### `POST /api/key-exchange/complete`

```json
{ "clientPayload": "<Base64>" }
```

Başarılı olunca sunucu bu kullanıcının AES anahtarını kaydeder ve güvenli mod mesajlaşması başlayabilir. Önce `init` çağrılmadıysa `409`, istemci verisi geçersizse `400` döner.

### Anahtar dağıtım yöntemleri

| Yöntem | `serverPublicData` | `clientPayload` | AES anahtarı |
| --- | --- | --- | --- |
| `rsa` | RSA-2048 açık anahtarı, SubjectPublicKeyInfo (DER), 294 byte | AES anahtarının RSA-OAEP-SHA256 ile şifrelenmiş hali, 256 byte | İstemcinin ürettiği 16 byte |
| `dh` | RFC 7919 `ffdhe2048` grubunda sunucunun açık değeri, 256 byte big-endian | İstemcinin açık değeri, 256 byte big-endian | HKDF(ortak sır, 256 byte big-endian) |
| `ecc` | P-256 açık anahtarı, SubjectPublicKeyInfo (DER), 91 byte | İstemcinin P-256 açık anahtarı, aynı biçimde | HKDF(ECDH x koordinatı, 32 byte) |
| `kyber` | ML-KEM-768 encapsulation key, FIPS 203 ham biçimi, 1184 byte | Kapsül (ciphertext), 1088 byte | HKDF(32 byte ortak sır) |

HKDF: SHA-256, salt boş, info `"CryptoRelayServer AES-128 key"` (ASCII), çıktı 16 byte.

Kyber'de bozuk bir kapsül hata vermez (ML-KEM implicit rejection), sadece anahtarlar farklı çıkar ve ilk şifreli mesaj çözülemez.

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
- Güvenli modda RSA, Diffie-Hellman, ECC ve Kyber kullanılabilir. RSA ve Diffie-Hellman için node-forge, ECC ve Kyber için noble kütüphanesi kullanılır (`wwwroot/lib`).
- AES için iki seçenek vardır: **Kütüphane** node-forge'u, **Manuel** ise Batuhan'ın yazdığı libcaesar'ı kullanır. libcaesar WebAssembly'ye derlenmiştir, derleme komutu `wwwroot/lib/libcaesar.NOTICE.txt` dosyasındadır. İkisi aynı biçimde şifreler, iki kullanıcı farklı seçim yapabilir. Manuel AES büyük PDF'lerde belirgin şekilde yavaştır.
- Metin mesajı ekrana gelince, PDF ise indirilince `ack` gönderilir.
- Oturum ve mesajlar tarayıcı sekmesinde saklanır. Aynı bilgisayarda iki hesabı denemek için iki ayrı sekme açılabilir.
