// Tarayıcının crypto.subtle arayüzü http://<ip> adreslerinde kapalıdır, bu yüzden forge kullanılır.
const forge = window.forge;

const IV_SIZE = 16;
export const AES_KEY_SIZE = 16;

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

// Şifreli veri = IV (16 byte) || AES-128-CBC şifreli metin (PKCS7)
function encrypt(key, buffer) {
    const iv = randomBinary(IV_SIZE);
    const cipher = forge.cipher.createCipher("AES-CBC", key);
    cipher.start({ iv });
    cipher.update(buffer);
    cipher.finish();
    return iv + cipher.output.getBytes();
}

function decrypt(key, buffer) {
    const iv = buffer.getBytes(IV_SIZE);
    const decipher = forge.cipher.createDecipher("AES-CBC", key);
    decipher.start({ iv });
    decipher.update(buffer);
    if (!decipher.finish()) throw new Error("Şifre çözülemedi.");
    return decipher.output.getBytes();
}

export function encryptText(key, text) {
    return forge.util.encode64(encrypt(key, forge.util.createBuffer(text, "utf8")));
}

export function decryptText(key, cipherText) {
    return forge.util.decodeUtf8(decrypt(key, forge.util.createBuffer(forge.util.decode64(cipherText))));
}

export async function encryptFile(key, file) {
    return new Blob([toBytes(encrypt(key, forge.util.createBuffer(await file.arrayBuffer())))]);
}

export async function decryptFile(key, file) {
    const content = decrypt(key, forge.util.createBuffer(await file.arrayBuffer()));
    return new Blob([toBytes(content)], { type: "application/pdf" });
}
