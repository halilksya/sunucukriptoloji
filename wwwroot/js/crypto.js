import * as library from "./aes-library.js";
import * as manual from "./aes-manual.js";

// Tarayıcının crypto.subtle arayüzü http://<ip> adreslerinde kapalıdır, bu yüzden forge kullanılır.
const forge = window.forge;

const IV_SIZE = 16;
export const AES_KEY_SIZE = 16;

// İkisi de aynı biçimde şifreler, bu yüzden iki kullanıcı farklı seçim yapabilir.
const implementations = { library, manual };

// forge ikili veriyi "her karakter bir byte" biçimindeki metinlerle taşır.
export function toBytes(binary) {
    return forge.util.binary.raw.decode(binary);
}

export function toBinary(bytes) {
    return forge.util.binary.raw.encode(bytes);
}

export function randomBinary(size) {
    return toBinary(crypto.getRandomValues(new Uint8Array(size)));
}

// cipher = { aes: "library" | "manual", key }
// Şifreli veri = IV (16 byte) || AES-128-CBC şifreli metin (PKCS7)
function encrypt({ aes, key }, data) {
    const iv = crypto.getRandomValues(new Uint8Array(IV_SIZE));
    const encrypted = implementations[aes].encrypt(toBytes(key), iv, data);

    const payload = new Uint8Array(IV_SIZE + encrypted.length);
    payload.set(iv);
    payload.set(encrypted, IV_SIZE);
    return payload;
}

function decrypt({ aes, key }, payload) {
    return implementations[aes].decrypt(toBytes(key), payload.subarray(0, IV_SIZE), payload.subarray(IV_SIZE));
}

export function encryptText(cipher, text) {
    return forge.util.binary.base64.encode(encrypt(cipher, new TextEncoder().encode(text)));
}

export function decryptText(cipher, cipherText) {
    return new TextDecoder().decode(decrypt(cipher, forge.util.binary.base64.decode(cipherText)));
}

export async function encryptFile(cipher, file) {
    return new Blob([encrypt(cipher, new Uint8Array(await file.arrayBuffer()))]);
}

export async function decryptFile(cipher, file) {
    const content = decrypt(cipher, new Uint8Array(await file.arrayBuffer()));
    return new Blob([content], { type: "application/pdf" });
}
