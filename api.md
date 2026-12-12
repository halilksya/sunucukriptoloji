# CryptoRelayServer API

- **Adres:** `http://<sunucu-ip>:5050`
- **Swagger:** `http://<sunucu-ip>:5050/swagger`

## Genel kurallar

- Gövdeler JSON, alan adları camelCase (`clientId`, `senderId`).
- Enum değerleri küçük harf: `insecure`, `secure`, `rsa`, `dh`, `ecc`, `kyber`, `text`, `file`, `pending`, `delivered`, `acknowledged`.
- `cipherText` gibi ikili veriler JSON'da Base64 olarak gider.
- Hatalar düz metin (Türkçe) olarak döner: `400` geçersiz istek, `403` yetkisiz istemci, `404` bulunamadı, `409` sıra hatası (inbox/dosya indirmede anahtar yok ya da inbox çekilmeden ACK gönderildi).

## Güvenli modda şifreli veri biçimi

```
şifreli veri = IV (16 byte) || AES-128-CBC şifreli metin (PKCS7)
```

Şifrelerken rastgele 16 byte IV üretilir ve başa eklenir. Çözerken ilk 16 byte IV olarak alınır. Gönderirken istemci kendi anahtarıyla şifreler, alırken yine kendi anahtarıyla çözer.

Güvenli bir istemci, sunucu onun AES anahtarını alana kadar mesaj gönderemez ve alamaz.

## Kullanım sırası

1. `connect` ile bağlan.
2. Güvenli moddaysan anahtar değişimini tamamla. (Anahtar değişimi endpoint'leri henüz eklenmedi, şimdilik anahtar debug endpoint'iyle atanır.)
3. Metin ya da PDF gönder.
4. Alıcı `inbox`'ı düzenli aralıklarla (1–2 sn) sorgular. Dosya mesajı varsa `file` ile indirir.
5. Alıcı her mesaj için `ack` gönderir.
6. Gönderen, mesajın durumunu `GET /api/messages/{id}` ile takip eder.

## Endpoint'ler

### `POST /api/session/connect`

```json
{ "clientId": "A", "mode": "secure", "method": "rsa" }
```

Güvensiz modda `method` gönderilmez. Güvenli modda zorunludur.

Aynı `clientId` ile tekrar bağlanmak önceki oturumu ve anahtarı siler, güvenli modda anahtar değişimi yeniden yapılmalıdır.

### `POST /api/messages/text`

Güvensiz:

```json
{ "senderId": "A", "recipientId": "B", "text": "Merhaba" }
```

Güvenli:

```json
{ "senderId": "A", "recipientId": "B", "cipherText": "<Base64>" }
```

Yanıt olarak dönen `messageId` saklanmalıdır.

### `POST /api/messages/file`

`multipart/form-data` ile gönderilir. Alanlar: `senderId`, `recipientId` ve `file`. Güvenli modda `file` alanına PDF'in şifreli hali konur.

```bash
curl -X POST http://<sunucu-ip>:5050/api/messages/file \
  -F senderId=A -F recipientId=B -F "file=@notlar.pdf"
```

### `GET /api/messages/inbox/{clientId}`

Bekleyen mesajları döner. Her mesaj sadece bir kez gelir.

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

### `GET /api/messages/{messageId}/file?clientId=B`

PDF'i indirir. Güvensiz modda ham PDF, güvenli modda şifreli veri döner.

### `POST /api/messages/{messageId}/ack?clientId=B`

Teslim onayı. Sadece mesaj inbox'tan alındıktan sonra gönderilebilir.

### `GET /api/messages/{messageId}`

Mesajın durumu: `pending` → `delivered` → `acknowledged`.

### `GET /api/session` ve `GET /api/health`

Bağlı istemcilerin listesi ve sunucu kontrolü. Test içindir.

## Geçici debug endpoint'leri

Anahtar değişimi eklenene kadar güvenli modu test etmek için ekledim. Teslimden önce kaldırılmalıdır. (DebugController.cs silinip dotnet build edilmesi yeterlidir.)

| Endpoint | Görev |
| --- | --- |
| `POST /api/debug/sessions/{clientId}/key` | İstemciye rastgele AES anahtarı atar |
| `POST /api/debug/encrypt-text` | `{ clientId, text }` → `cipherText` |
| `POST /api/debug/decrypt-text` | `{ clientId, cipherText }` → `text` |
| `POST /api/debug/encrypt-file` | multipart `clientId`, `file` → şifreli dosya |
| `POST /api/debug/decrypt-file` | multipart `clientId`, `file` → PDF |