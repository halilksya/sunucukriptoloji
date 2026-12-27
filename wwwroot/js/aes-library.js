const forge = window.forge;

// CBC ve PKCS7 dolgusunu da forge yapar.
function run(cipher, iv, data) {
    cipher.start({ iv: forge.util.createBuffer(iv) });
    cipher.update(forge.util.createBuffer(data));
    if (!cipher.finish()) throw new Error("Şifre çözülemedi.");
    return forge.util.binary.raw.decode(cipher.output.getBytes());
}

export function encrypt(key, iv, data) {
    return run(forge.cipher.createCipher("AES-CBC", forge.util.createBuffer(key)), iv, data);
}

export function decrypt(key, iv, data) {
    return run(forge.cipher.createDecipher("AES-CBC", forge.util.createBuffer(key)), iv, data);
}
