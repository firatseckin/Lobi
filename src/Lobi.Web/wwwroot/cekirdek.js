// Sayfanın altyapısı: DOM kurma ve güncelleme, telefonda saklama, sunucuyla konuşma.
// Sunucudan gelen her metin yalnızca metin düğümü ya da öznitelik olarak yazılır; HTML olarak hiç yorumlanmaz.

const OLAYLAR = ["onclick", "oninput", "onsubmit"];

/**
 * Eleman kurar: h("p", { class: "ikinci" }, "metin", baskaEleman).
 * Özel alanlar: style (nesne), renk (takım rengi değişkenleri), deger (input değeri), on... (olaylar).
 */
export function h(etiket, ozellikler, ...cocuklar) {
  const el = document.createElement(etiket);
  for (const [ad, deger] of Object.entries(ozellikler ?? {})) {
    if (deger === null || deger === undefined || deger === false) continue;
    if (ad === "style") for (const [k, v] of Object.entries(deger)) el.style.setProperty(k, v);
    else if (ad === "renk") window.takimRengiUygula(el, deger);
    else if (ad === "deger") el.value = deger;
    else if (OLAYLAR.includes(ad)) el[ad] = deger;
    else el.setAttribute(ad, deger === true ? "" : deger);
  }
  ekle(el, cocuklar);
  return el;
}

function ekle(el, cocuklar) {
  for (const c of cocuklar) {
    if (c === null || c === undefined || c === false) continue;
    if (Array.isArray(c)) ekle(el, c);
    else el.append(c instanceof Node ? c : document.createTextNode(String(c)));
  }
}

/** ikonlar/ klasöründeki çizgi ikon; rengi yazıdan gelir. */
export function ik(ad, sinif = "") {
  const el = h("span", { class: `ik ${sinif}`.trim(), "aria-hidden": "true" });
  el.style.setProperty("-webkit-mask-image", `url("ikonlar/${ad}.svg")`);
  el.style.setProperty("mask-image", `url("ikonlar/${ad}.svg")`);
  return el;
}

/**
 * Ekrandaki ağacı yeni çizilene benzetir. Değişmeyen düğümler yerinde kaldığı için yazılan metin, odak,
 * kaydırma ve animasyonlar bozulmaz. data-izle taşıyan elemanın metni değişirse "degisti" hareketi oynar.
 */
export function yamala(eski, yeni) {
  if (eski.nodeType === Node.TEXT_NODE && yeni.nodeType === Node.TEXT_NODE) {
    if (eski.data !== yeni.data) eski.data = yeni.data;
    return;
  }
  if (eski.nodeName !== yeni.nodeName || eski.dataset?.anahtar !== yeni.dataset?.anahtar) {
    eski.replaceWith(yeni);
    return;
  }

  for (const { name } of [...eski.attributes]) if (!yeni.hasAttribute(name)) eski.removeAttribute(name);
  for (const { name, value } of yeni.attributes) if (eski.getAttribute(name) !== value) eski.setAttribute(name, value);
  for (const olay of OLAYLAR) if (eski[olay] !== yeni[olay]) eski[olay] = yeni[olay];
  if (eski.nodeName === "INPUT" && eski.value !== yeni.value) eski.value = yeni.value;

  const izlenen = eski.dataset?.izle !== undefined ? eski.textContent : null;
  const eskiler = [...eski.childNodes], yeniler = [...yeni.childNodes];
  yeniler.forEach((y, i) => (eskiler[i] ? yamala(eskiler[i], y) : eski.append(y)));
  eskiler.slice(yeniler.length).forEach(e => e.remove());
  if (izlenen !== null && izlenen !== eski.textContent) {
    eski.classList.remove("degisti");
    void eski.offsetWidth; // Sınıf yeniden eklenince hareket baştan başlasın.
    eski.classList.add("degisti");
  }
}

// ---- Telefonda saklama ----

const bellek = new Map(); // Gizli sekmede localStorage kapalı olabilir.
export const depo = {
  al(ad) {
    try { return JSON.parse(localStorage.getItem(`lobi.${ad}`)) ?? bellek.get(ad) ?? null; }
    catch { return bellek.get(ad) ?? null; }
  },
  yaz(ad, deger) {
    bellek.set(ad, deger);
    try { localStorage.setItem(`lobi.${ad}`, JSON.stringify(deger)); } catch { /* bellekte durur */ }
  },
  sil(ad) {
    bellek.delete(ad);
    try { localStorage.removeItem(`lobi.${ad}`); } catch { /* bellekten silindi */ }
  },
};

/** Oy sayımı için rastgele cihaz kimliği; ilk açılışta üretilir. */
function cihaz() {
  let kimlik = depo.al("cihaz");
  if (!kimlik) {
    // randomUUID yalnızca https'te var; yerel ağ adresi http olduğu için yedeği gerekir.
    kimlik = crypto.randomUUID?.()
      ?? [...crypto.getRandomValues(new Uint8Array(16))].map(b => b.toString(16).padStart(2, "0")).join("");
    depo.yaz("cihaz", kimlik);
  }
  return kimlik;
}

// ---- Sunucu ----

const ZAMAN_ASIMI = 10000;
const adres = (yol, k, ek = "") => `${yol}?k=${encodeURIComponent(k)}${ek}`;

async function getir(url, secenekler, iptal) {
  const denetim = new AbortController();
  const kes = () => denetim.abort();
  const saat = setTimeout(kes, ZAMAN_ASIMI);
  iptal?.addEventListener("abort", kes);
  try {
    const yanit = await fetch(url, { ...secenekler, cache: "no-store", signal: denetim.signal });
    const json = yanit.status === 204 ? null : await yanit.json().catch(() => null);
    return { durum: yanit.status, json };
  } catch {
    return { durum: 0, json: null };
  } finally {
    clearTimeout(saat);
    iptal?.removeEventListener("abort", kes);
  }
}

/**
 * Bir kaydı okur. Sonuç: "ayni" (değişmemiş), "yeni" (json dolu), "red" (sunucu Türkçe nedeniyle geri
 * çevirdi) ya da "yok" (sunucuya ulaşılamadı).
 */
export async function oku(yol, k, surum, iptal) {
  const { durum, json } = await getir(adres(yol, k, surum ? `&v=${surum}` : ""), {}, iptal);
  if (durum === 204) return { sonuc: "ayni" };
  if (durum === 200 && json) return { sonuc: "yeni", json };
  if (durum >= 400 && durum < 500 && durum !== 429 && json?.hata) return { sonuc: "red", durum, mesaj: json.hata };
  return { sonuc: "yok", mesaj: json?.hata };
}

/**
 * Yazma isteği. ok false ise mesaj ekrana yazılır; belirsiz true ise istek sunucuya ulaşmış ama yanıtı
 * kaybolmuş olabilir.
 */
export async function yaz(yol, k, govde) {
  const { durum, json } = await getir(adres(yol, k), {
    method: "POST",
    headers: { "Content-Type": "application/json", "X-Cihaz": cihaz() },
    body: govde === undefined ? undefined : JSON.stringify(govde),
  });
  if (durum === 200 && json) return { ok: true, json };
  if (json?.hata) return { ok: false, durum, mesaj: json.hata };
  return { ok: false, durum, belirsiz: true, mesaj: "Bağlantı kurulamadı. Birazdan tekrar dene." };
}

// ---- Yazı ----

const AYLAR = ["Ocak", "Şubat", "Mart", "Nisan", "Mayıs", "Haziran", "Temmuz", "Ağustos", "Eylül", "Ekim", "Kasım", "Aralık"];

/** Sunucunun saat dilimsiz tarihi, aynı saat olarak. */
function tarih(metin) {
  const p = /^(\d+)-(\d+)-(\d+)T(\d+):(\d+)/.exec(metin ?? "");
  return p && new Date(p[1], p[2] - 1, p[3], p[4], p[5]);
}

export function saat(metin) {
  const t = tarih(metin);
  return t && `${String(t.getHours()).padStart(2, "0")}.${String(t.getMinutes()).padStart(2, "0")}`;
}

export function gun(metin) {
  const t = tarih(metin);
  if (!t) return "tarih belli değil";
  const bugun = new Date();
  const fark = Math.round((new Date(t).setHours(0, 0, 0, 0) - bugun.setHours(0, 0, 0, 0)) / 86400000);
  return { "-1": "dün", 0: "bugün", 1: "yarın" }[fark] ?? `${t.getDate()} ${AYLAR[t.getMonth()]}`;
}

/** "Yarı Final" -> "Yarı final" */
export const cumle = metin => (metin ? metin[0] + metin.slice(1).toLocaleLowerCase("tr") : "");

/** "Team Vitamin" -> "Team Vitamin’i"; ek yazılıştan belli olmuyorsa "KATZ takımını". */
export function belirtme(ad) {
  const belirsiz = `${ad} takımını`;
  const kucuk = ad.toLocaleLowerCase("tr");
  const unlu = [...kucuk].filter(c => "aıoueiöü".includes(c)).pop();
  const son = kucuk[kucuk.length - 1] ?? "";
  if (!unlu || !/\p{L}/u.test(son)) return belirsiz;
  // Büyük harfle biten kısaltmanın (FK, SK) okunuşu yazılışından belli olmaz.
  if (/\p{Lu}{2}$/u.test(ad)) return belirsiz;
  const ek = { a: "ı", ı: "ı", o: "u", u: "u", e: "i", i: "i", ö: "ü", ü: "ü" }[unlu];
  return `${ad}’${"aıoueiöü".includes(son) ? "y" : ""}${ek}`;
}

/** 6 -> "6’sı" */
export function iyelik(sayi) {
  const ek = sayi % 10
    ? ["", "i", "si", "ü", "ü", "i", "sı", "si", "i", "u"][sayi % 10]
    : { 0: "ı", 10: "u", 20: "si", 30: "u" }[sayi] ?? "ı";
  return `${sayi}’${ek}`;
}

/** Takım renginin koyu zeminde okunur hali (koyu renkler beyaza açılır). */
export function okunurRenk(hex) {
  let r = [1, 3, 5].map(i => parseInt(hex.slice(i, i + 2), 16));
  if (r.some(Number.isNaN)) return "var(--metin)";
  while (0.3 * r[0] + 0.59 * r[1] + 0.11 * r[2] < 125) r = r.map(v => v * 0.85 + 255 * 0.15);
  return `rgb(${r.map(Math.round).join(",")})`;
}
