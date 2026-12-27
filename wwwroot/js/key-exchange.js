import * as api from "./api.js";
import { AES_KEY_SIZE, randomBinary, toBinary, toBytes } from "./crypto.js";
import { ml_kem768, p256 } from "../lib/noble.min.js";

const forge = window.forge;
const BigInteger = forge.jsbn.BigInteger;

// RFC 7919 ffdhe2048 grubu, sunucudakiyle aynı olmalıdır.
const DH_GENERATOR = new BigInteger("2", 10);
const DH_PRIME = new BigInteger(
    "ffffffffffffffffadf85458a2bb4a9aafdc5620273d3cf1d8b9c583ce2d3695" +
    "a9e13641146433fbcc939dce249b3ef97d2fe363630c75d8f681b202aec4617a" +
    "d3df1ed5d5fd65612433f51f5f066ed0856365553ded1af3b557135e7f57c935" +
    "984f0c70e0e68b77e2a689daf3efe8721df158a136ade73530acca4f483a797a" +
    "bc0ab182b324fb61d108a94bb2c8e3fbb96adab760d7f4681d4f42a3de394df4" +
    "ae56ede76372bb190b07a7c8ee0a6d709e02fce1cdf7e2ecc03404cd28342f61" +
    "9172fe9ce98583ff8e4f1232eef28183c3fe3b1b4c6fad733bb5fcbc2ec22005" +
    "c58ef1837d1683b2c6f34a26c1b2effa886b423861285c97ffffffffffffffff", 16);
const DH_SIZE = 256;
const DH_PRIVATE_KEY_SIZE = 32;

// P-256 açık anahtarının SubjectPublicKeyInfo (DER) başlığı sabittir, ardından 65 byte'lık nokta gelir.
const P256_HEADER = forge.util.hexToBytes("3059301306072a8648ce3d020106082a8648ce3d030107034200");

const HKDF_INFO = "CryptoRelayServer AES-128 key";

function toInteger(binary) {
    return new BigInteger(forge.util.bytesToHex(binary), 16);
}

function toFixedBinary(integer, size) {
    return forge.util.hexToBytes(integer.toString(16).padStart(size * 2, "0"));
}

function hmacSha256(key, data) {
    const hmac = forge.hmac.create();
    hmac.start("sha256", key);
    hmac.update(data);
    return hmac.digest().getBytes();
}

// HKDF-SHA256. 16 byte tek bloğa sığdığı için genişletme adımı bir kez yapılır.
function deriveAesKey(sharedSecret) {
    const emptySalt = "\0".repeat(32);
    const pseudoRandomKey = hmacSha256(emptySalt, sharedSecret);
    return hmacSha256(pseudoRandomKey, HKDF_INFO + "\x01").slice(0, AES_KEY_SIZE);
}

// AES anahtarını istemci üretir, sunucunun açık anahtarıyla şifreleyip gönderir.
function respondRsa(serverPublicData) {
    const publicKey = forge.pki.publicKeyFromAsn1(forge.asn1.fromDer(serverPublicData));
    const aesKey = randomBinary(AES_KEY_SIZE);
    const clientPayload = publicKey.encrypt(aesKey, "RSA-OAEP", {
        md: forge.md.sha256.create(),
        mgf1: { md: forge.md.sha256.create() }
    });

    return { aesKey, clientPayload };
}

// Anahtar ağdan hiç geçmez, iki taraf aynı ortak sırdan türetir.
function respondDh(serverPublicData) {
    const serverPublicKey = toInteger(serverPublicData);
    const upperLimit = DH_PRIME.subtract(BigInteger.ONE);
    if (serverPublicKey.compareTo(BigInteger.ONE) <= 0 || serverPublicKey.compareTo(upperLimit) >= 0)
        throw new api.ApiError("Sunucunun DH değeri geçersiz.");

    const privateKey = toInteger(randomBinary(DH_PRIVATE_KEY_SIZE));
    const sharedSecret = serverPublicKey.modPow(privateKey, DH_PRIME);

    return {
        aesKey: deriveAesKey(toFixedBinary(sharedSecret, DH_SIZE)),
        clientPayload: toFixedBinary(DH_GENERATOR.modPow(privateKey, DH_PRIME), DH_SIZE)
    };
}

// Diffie-Hellman'ın eliptik eğri hali. Ortak sır, ortak noktanın x koordinatıdır.
function respondEcc(serverPublicData) {
    if (!serverPublicData.startsWith(P256_HEADER))
        throw new api.ApiError("Sunucunun ECC anahtarı geçersiz.");

    const serverPublicKey = toBytes(serverPublicData.slice(P256_HEADER.length));
    const { secretKey } = p256.keygen();
    const sharedPoint = p256.getSharedSecret(secretKey, serverPublicKey);

    return {
        aesKey: deriveAesKey(toBinary(sharedPoint.slice(1))),
        clientPayload: P256_HEADER + toBinary(p256.getPublicKey(secretKey, false))
    };
}

// Ortak sırrı istemci üretir, sunucunun anahtarıyla kapsülleyip gönderir (ML-KEM-768).
function respondKyber(serverPublicData) {
    const { cipherText, sharedSecret } = ml_kem768.encapsulate(toBytes(serverPublicData));
    return { aesKey: deriveAesKey(toBinary(sharedSecret)), clientPayload: toBinary(cipherText) };
}

const responders = { rsa: respondRsa, dh: respondDh, ecc: respondEcc, kyber: respondKyber };

export async function exchangeKey(method) {
    const { serverPublicData } = await api.initKeyExchange();
    const { aesKey, clientPayload } = responders[method](forge.util.decode64(serverPublicData));
    await api.completeKeyExchange(forge.util.encode64(clientPayload));
    return aesKey;
}
