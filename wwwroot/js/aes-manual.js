// libcaesar tek seferde bir blok (16 byte) işler. Blokları zincirleyen CBC ve PKCS7 dolgusu buradadır.
const { instance } = await WebAssembly.instantiateStreaming(fetch(new URL("../lib/libcaesar.wasm", import.meta.url)));
const aes = instance.exports;

const BLOCK_SIZE = 16;
const KEY_SIZE = 16;
const PAGE_SIZE = 65536;

// Kütüphaneyle veri alışverişi için ayrılan bellek: anahtar, blok, genişletilmiş anahtar.
const keyAddress = aes.memory.grow(1) * PAGE_SIZE;
const blockAddress = keyAddress + KEY_SIZE;
const scheduleAddress = blockAddress + BLOCK_SIZE;
const keyBytes = new Uint8Array(aes.memory.buffer, keyAddress, KEY_SIZE);
const block = new Uint8Array(aes.memory.buffer, blockAddress, BLOCK_SIZE);

function addPadding(data) {
    const size = BLOCK_SIZE - data.length % BLOCK_SIZE;
    const padded = new Uint8Array(data.length + size).fill(size, data.length);
    padded.set(data);
    return padded;
}

function removePadding(data) {
    const size = data.at(-1);
    if (size < 1 || size > BLOCK_SIZE || data.subarray(-size).some(byte => byte !== size))
        throw new Error("Şifre çözülemedi.");
    return data.slice(0, -size);
}

export function encrypt(key, iv, data) {
    keyBytes.set(key);
    aes.aes128_init_enc(scheduleAddress, keyAddress);

    const result = addPadding(data);
    block.set(iv);

    // Her blok şifrelenmeden önce bir önceki şifreli blokla XOR'lanır, ilki IV ile.
    for (let offset = 0; offset < result.length; offset += BLOCK_SIZE) {
        for (let i = 0; i < BLOCK_SIZE; i++) block[i] ^= result[offset + i];
        aes.aes128_encrypt_block(scheduleAddress, blockAddress);
        result.set(block, offset);
    }

    return result;
}

export function decrypt(key, iv, data) {
    if (data.length === 0 || data.length % BLOCK_SIZE !== 0) throw new Error("Şifre çözülemedi.");

    keyBytes.set(key);
    aes.aes128_init_dec(scheduleAddress, keyAddress);

    const result = new Uint8Array(data.length);
    let previous = iv;

    for (let offset = 0; offset < data.length; offset += BLOCK_SIZE) {
        const current = data.subarray(offset, offset + BLOCK_SIZE);
        block.set(current);
        aes.aes128_decrypt_block(scheduleAddress, blockAddress);
        for (let i = 0; i < BLOCK_SIZE; i++) result[offset + i] = block[i] ^ previous[i];
        previous = current;
    }

    return removePadding(result);
}
