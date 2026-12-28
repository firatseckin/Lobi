// Lobi'nin telefon sayfası: yollar, 2 saniyelik yoklama ve ekranlar.
import { h, ik, yamala, depo, oku, yaz, saat, gun, cumle, belirtme, iyelik, okunurRenk } from "./cekirdek.js";

const YOKLAMA = 2000;
const HATALI_YOKLAMA = 10000; // Silinmiş kayıt ya da kapatılmış bağlantı daha seyrek sorulur.
const K = new URLSearchParams(location.search).get("k") ?? "";

// ---- Durum ----

const veri = new Map(); // kaynak kimliği -> son yanıt
const redler = new Map(); // kaynak kimliği -> { durum, mesaj }
const mesgul = new Set(); // yanıtı beklenen düğmeler
const sekmeler = new Map(); // turnuva -> açık sekme; geri dönünce aynı yerde kalınsın
let rota = { ad: "ana" };
let yerel = {}; // Ekranın kendi durumu (form alanları); yol değişince sıfırlanır.
let hataSayisi = 0;
let sunucuMesaji = null;

const kimlik = (yol, k = K) => `${k} ${yol}`;
const kaynak = (yol, k = K) => ({ yol, k, id: kimlik(yol, k) });
const oku1 = (yol, k = K) => veri.get(kimlik(yol, k));

function rotaCoz() {
  const [, ad = "", id] = location.hash.split("/");
  if ((ad === "mac" || ad === "turnuva") && /^\d+$/.test(id ?? "")) return { ad, id: Number(id) };
  return { ad: ["turnuvalar", "takimim", "kayit", "takim", "hakem"].includes(ad) ? ad : "ana" };
}

// ---- Yoklama ----

let zamanlayici, denetim, turda = false, tekrar = false, yazmaNo = 0;

/** Ekranın kaynaklarını sırayla okur. Aynı anda tek tur çalışır; sıradaki tur öncekinden sonra kurulur. */
async function yokla() {
  if (turda) { tekrar = true; return; }
  turda = true;
  clearTimeout(zamanlayici);
  denetim = new AbortController();
  const { signal } = denetim;
  const bakilan = new Set();
  let degisti = false, ulasilamadi = false, reddedildi = false;

  for (;;) {
    // Kaynak listesi gelen veriyle uzayabilir (Takımım önce özeti okur, sonra turnuvayı).
    const s = ekranlar[rota.ad].kaynaklar().find(x => !bakilan.has(x.id));
    if (!s || signal.aborted) break;
    bakilan.add(s.id);
    const no = yazmaNo;
    const y = await oku(s.yol, s.k, redler.has(s.id) ? null : veri.get(s.id)?.surum, signal);
    if (signal.aborted) break;
    // Okuma sürerken yazma olduysa bu yanıt eskidir.
    if (no !== yazmaNo) { tekrar = true; break; }
    if (y.sonuc === "yok") { ulasilamadi = true; sunucuMesaji = y.mesaj ?? null; break; }
    if (y.sonuc === "red") {
      reddedildi = true;
      degisti ||= redler.get(s.id)?.mesaj !== y.mesaj;
      redler.set(s.id, y);
      break;
    }
    if (redler.delete(s.id)) degisti = true;
    if (y.sonuc === "yeni") { veri.set(s.id, y.json); degisti = true; }
  }

  turda = false;
  if (!signal.aborted) {
    const once = hataSayisi;
    hataSayisi = ulasilamadi ? hataSayisi + 1 : 0;
    if (degisti || once !== hataSayisi) ciz();
  }
  clearTimeout(zamanlayici);
  if (tekrar || signal.aborted) { tekrar = false; yokla(); return; }
  if (!document.hidden) zamanlayici = setTimeout(yokla, reddedildi ? HATALI_YOKLAMA : YOKLAMA);
}

/** Beklemeden yeniden okur. */
function hemenYokla() {
  clearTimeout(zamanlayici);
  yokla();
}

document.addEventListener("visibilitychange", () => { if (!document.hidden) hemenYokla(); });
window.addEventListener("online", hemenYokla);

/** Yazar; başarılıysa yanıtı hedef kaynağının yeni hali sayar. */
async function gonder(yol, govde, { k = K, hedef } = {}) {
  yazmaNo++;
  const y = await yaz(yol, k, govde);
  yazmaNo++;
  if (y.ok && hedef) veri.set(kimlik(hedef, k), y.json);
  return y;
}

/** İşi bir kez yürütür: bitene kadar düğmesi kapalıdır, ikinci dokunuş sayılmaz. */
async function yurut(ad, is) {
  if (mesgul.has(ad)) return;
  mesgul.add(ad);
  ciz();
  try { await is(); } finally {
    mesgul.delete(ad);
    ciz();
    // Yazma ekranın kaynağını değiştirmiş olabilir (başvurudan davet sayfasına geçiş).
    if (ekranlar[rota.ad].kaynaklar().some(s => !veri.has(s.id))) hemenYokla();
  }
}

let bildirimSaati;
function bildir(metin) {
  const el = document.getElementById("bildirim");
  el.textContent = metin;
  el.classList.add("acik");
  clearTimeout(bildirimSaati);
  bildirimSaati = setTimeout(() => el.classList.remove("acik"), 3500);
}

// ---- Çizim ve geçiş ----

const kok = document.getElementById("sayfa");
let cizilenRota = null;

function ciz() {
  document.getElementById("kopuk").hidden = hataSayisi < 2;
  const ekran = ekranlar[rota.ad];
  const kaynaklar = ekran.kaynaklar();
  const red = kaynaklar.map(s => redler.get(s.id)).find(Boolean);
  const eksik = kaynaklar.some(s => !veri.has(s.id));
  const yeni = red ? redEkrani(red) : eksik ? bekleme() : ekran.ciz();

  const ad = `${rota.ad}/${rota.id ?? ""}`;
  if (cizilenRota === ad && kok.firstChild) yamala(kok.firstChild, yeni);
  else kok.replaceChildren(yeni);
  cizilenRota = ad;
}

function baslik(metin) {
  document.title = metin ? `${metin} | Lobi` : "Lobi";
}

const kaydirma = new Map();
let gecmis = 0, dokunuldu = false;
history.scrollRestoration = "manual";
document.addEventListener("click", o => { if (!o.defaultPrevented && o.target.closest('a[href^="#"]')) dokunuldu = true; });

function yolDegisti() {
  // Tarayıcı bu olaydan önce kaydırmış olabilir; son konum kaydırma dinleyicisinde tutulur.
  rota = rotaCoz();
  yerel = {};
  cizilenRota = null;
  gecmis = Math.max(0, gecmis + (dokunuldu ? 1 : -1));
  denetim?.abort();
  ciz();
  scrollTo(0, dokunuldu ? 0 : kaydirma.get(location.hash) ?? 0);
  dokunuldu = false;
  if (!turda) hemenYokla();
}
window.addEventListener("hashchange", yolDegisti);
let sonHash = location.hash;
window.addEventListener("scroll", () => { if (location.hash === sonHash) kaydirma.set(sonHash, scrollY); }, { passive: true });
window.addEventListener("hashchange", () => { sonHash = location.hash; });

function geri(varsayilan) {
  if (gecmis > 0) history.back();
  else { dokunuldu = true; location.hash = varsayilan; }
}

// ---- Paylaşma ----

const baglanti = (hash, k = K) => `${location.origin}/?k=${encodeURIComponent(k)}${hash}`;
const whatsapp = (metin, url) => `https://wa.me/?text=${encodeURIComponent(`${metin}\n${url}`)}`;

async function paylas(metin, url) {
  // Paylaşma penceresi yalnızca https'te var; yoksa doğrudan WhatsApp açılır.
  if (!navigator.share) { window.open(whatsapp(metin, url), "_blank", "noopener"); return; }
  try { await navigator.share({ text: metin, url }); } catch { /* vazgeçti */ }
}

async function kopyala(metin) {
  let oldu = false;
  try { await navigator.clipboard.writeText(metin); oldu = true; } catch {
    const alan = h("textarea", { readonly: true, style: { position: "fixed", opacity: "0" } }, metin);
    document.body.append(alan);
    alan.select();
    try { oldu = document.execCommand("copy"); } catch { /* aşağıda söylenir */ }
    alan.remove();
  }
  bildir(oldu ? "Bağlantı kopyalandı." : "Kopyalanamadı. WhatsApp’ta paylaşmayı dene.");
}

const paylasDugmesi = (metin, url, sinif = "dgm") =>
  h("a", { class: sinif, href: whatsapp(metin, url), target: "_blank", rel: "noopener noreferrer" },
    ik("message-circle", "k20"), "WhatsApp’ta paylaş");

// ---- Ortak parçalar ----

const rengi = hex => window.takimRengi(hex);

/** Takım kodu ya da skor; 4 ve 5 harfli kod aynı yere sığsın diye küçülür. */
function kod(metin, taban, ozellik = {}) {
  const oran = metin.length > 4 ? 0.68 : metin.length > 3 ? 0.84 : 1;
  const { class: sinif = "", style = {}, ...diger } = ozellik;
  return h("span", {
    class: `skor ${sinif}`.trim(),
    style: oran < 1 || ozellik.boyutlu ? { "font-size": `${Math.round(taban * oran)}px`, ...style } : style,
    ...diger, boyutlu: null,
  }, metin);
}

const egik = (takim, taban = 25) => h("span", { class: "egik tk", renk: takim.rozetRengi }, kod(takim.kisaltma, taban));
const egikYazi = (renk, metin) => h("span", { class: "egik tk", renk }, h("span", { class: "skor" }, metin));
const egikBos = metin => h("span", { class: "egik bos" }, h("span", { class: "skor" }, metin));
const canliEtiketi = () => h("span", { class: "canli" }, h("span", { class: "nabiz" }), "CANLI");
const oynaniyor = metin => h("span", { class: "oynaniyor" }, h("span", { class: "nabiz" }), metin);
const bolum = (ad, sag, ...icerik) =>
  h("section", { class: "bolum" }, h("div", { class: "bas" }, h("h2", null, ad), sag), icerik);
const not = metin => h("p", { class: "ikinci kucuk" }, metin);
const sagNot = metin => h("span", { class: "ikinci kucuk" }, metin);
const hataYazisi = metin => metin && h("p", { class: "hata", role: "alert" }, metin);
const bos = (metin, ...ek) => h("div", { class: "bos-durum" }, h("p", { class: "ikinci" }, metin), ek);
const logo = () => h("img", { src: "logo.png", alt: "Lobi", width: "40", height: "40" });
const yuvarlak = (ad, etiket, onclick, sinif = "k20") =>
  h("button", { type: "button", class: "yvr", "aria-label": etiket, onclick }, ik(ad, sinif));

const skorYazisi = m => `${m.skor1}–${m.skor2}`;
const ligMi = m => /hafta/i.test(m.turAdi);
const seriBitti = m => m.seriUzunlugu !== null && Math.max(m.skor1, m.skor2) > m.seriUzunlugu / 2;
const haritaNo = m => m.skor1 + m.skor2 + 1;
const kazananNo = m => (m.durum !== "oynandi" ? 0 : Math.sign(m.skor1 - m.skor2));

/** "Yarı final, 3. harita" ya da "Mahalle Ligi, 5. hafta" */
function macYeri(m) {
  const tur = cumle(m.turAdi);
  if (m.durum === "canli" && m.brans === "espor" && !seriBitti(m)) return `${tur}, ${haritaNo(m)}. harita`;
  return ligMi(m) ? `${m.turnuvaAdi}, ${tur}` : tur;
}

/** Canlı maçın o anı: "38. dakika", "3. harita". */
function canliAn(m) {
  if (m.brans === "saha") return m.sonDakika === null ? "canlı" : `${m.sonDakika}. dakika`;
  return seriBitti(m) ? "seri bitti" : `${haritaNo(m)}. harita`;
}

function bilet(m, { an = canliAn(m), nabiz = false } = {}) {
  const kazanan = kazananNo(m);
  const yan = (takim, yon, kaybetti) => [
    h("span", { class: `r ${yon} tk${kaybetti ? " yenik" : ""}`, renk: takim.rozetRengi }),
    kod(takim.kisaltma, 36, { class: "k", style: { color: kaybetti ? "#ffffff" : rengi(takim.rozetRengi).y } }),
  ];
  const [r1, k1] = yan(m.takim1, "sol", kazanan < 0);
  const [r2, k2] = yan(m.takim2, "sag", kazanan > 0);
  const planli = m.durum === "planlandi";
  const ust = planli ? saat(m.tarih) ?? "VS" : skorYazisi(m);
  const alt = planli ? gun(m.tarih) : m.durum === "canli" ? an : null;
  return h("a", {
    class: "bilet", href: `#/mac/${m.id}`, "data-anahtar": `m${m.id}`,
    "aria-label": `${m.takim1.ad}, ${m.takim2.ad}: ${ust} ${alt ?? ""}`.trim(),
  }, r1, r2, k1,
  h("span", { class: `o${m.durum === "oynandi" ? " sonuc" : ""}` },
    h("span", { class: "skor", "data-izle": m.durum === "canli" }, ust),
    alt && (nabiz ? h("span", { class: "oynaniyor", style: { "font-size": "12px", "line-height": "14px", gap: "8px" } }, h("span", { class: "nabiz" }), alt) : h("span", { class: "ikinci kucuk" }, alt))),
  k2);
}

function karo(t, altYazi) {
  const biten = t.durum === "tamamlandi";
  const saha = t.oyun.brans === "saha";
  const [a, b, y] = biten ? ["#ffd676", "#ffb520", "#2a1c00"] : saha ? ["#2e7d32", "#15491a", "#ffffff"] : ["#7c5cff", "#4524b8", "#ffffff"];
  return h("a", { class: "karo", href: `#/turnuva/${t.id}`, "data-anahtar": `t${t.id}`, style: { "--a": a, "--b": b, "--y": y } },
    ik(biten ? "crown" : saha ? "trophy" : "gamepad-2"), h("b", null, t.ad), h("span", null, altYazi));
}
const biteninYazisi = t => (t.sampiyon ? `Şampiyon ${t.sampiyon.ad}` : "Tamamlandı");
const asamasi = t => (t.asama ? cumle(t.asama) : "yakında");

function menu(secili) {
  const bag = (ad, hash, ikon, metin) =>
    h("a", { href: hash, "aria-current": secili === ad && "page" }, h("span", null, ik(ikon)), metin);
  return h("nav", { class: "menu", "aria-label": "Ana menü" },
    bag("ana", "#/", "house", "Ana sayfa"), bag("turnuvalar", "#/turnuvalar", "trophy", "Turnuvalar"),
    bag("takimim", "#/takimim", "star", "Takımım"));
}

const sayfaKur = (ust, icerik, secili) =>
  h("div", { class: `tel${secili ? " menulu" : ""}` }, ust, h("main", { class: "sayfa" }, icerik), secili && menu(secili));

const takipSayfasi = () => !["kayit", "takim", "hakem"].includes(rota.ad);

/** İlk veri gelene kadar. */
function bekleme() {
  const secili = { mac: "ana", turnuva: "turnuvalar" }[rota.ad] ?? rota.ad;
  return h("div", { class: `tel${takipSayfasi() ? " menulu" : ""}` }, h("div", { class: "tam" }, h("img", { src: "logo.png", alt: "" }),
    h("p", { class: "ikinci" }, sunucuMesaji ?? (hataSayisi ? "Lobi’ye ulaşılamıyor, yeniden deneniyor." : "Yükleniyor"))), takipSayfasi() && menu(secili));
}

/** Kapatılmış bağlantı ya da silinmiş kayıt: nedenini sunucu Türkçe söyler. */
function redEkrani({ durum, mesaj }) {
  baslik("");
  const anaSayfaya = durum === 404 && takipSayfasi() && rota.ad !== "ana";
  const eskiBasvuru = rota.ad === "kayit" && basvurum();
  return h("div", { class: "tel" }, h("div", { class: "tam" }, h("img", { src: "logo.png", alt: "" }),
    h("h1", null, durum === 403 ? "Bu bağlantı açılmıyor" : "Bu sayfa açılamadı"),
    h("p", { class: "ikinci" }, mesaj),
    durum === 403 && h("p", { class: "ikinci kucuk" }, "Organizatörden yeni bağlantıyı iste ya da karekodu yeniden okut."),
    anaSayfaya
      ? h("a", { class: "dgm", href: "#/" }, "Ana sayfaya dön")
      : h("button", { type: "button", class: "dgm cizgili", onclick: hemenYokla }, "Yeniden dene"),
    eskiBasvuru && h("button", { type: "button", class: "yalin", onclick: yeniBasvuru }, "Yeni başvuru yap")));
}

// ---- Takımım ----

const takimim = () => depo.al("takim");

function takipEt(takim) {
  depo.yaz("takim", takim && { id: takim.id, ad: takim.ad, kisaltma: takim.kisaltma, rozetRengi: takim.rozetRengi });
}

const oynar = (m, takimId) => m.takim1.id === takimId || m.takim2.id === takimId;

/** Takımın gösterilecek turnuvası: canlı maçı olan, yoksa en yakın maçlı, yoksa süren, yoksa sonuncusu. */
function takimTurnuvasi(ozet, takim) {
  const benim = ozet.turnuvalar.filter(t => t.takimIdleri.includes(takim.id) && !t.kayitAcik);
  const mac = [...ozet.canliMaclar, ...ozet.siradakiMaclar].find(m => oynar(m, takim.id));
  return benim.find(t => t.id === mac?.turnuvaId) ?? benim.find(t => t.durum === "devamEdiyor") ?? benim[0] ?? null;
}

// ---- Ana sayfa ----

const ana = {
  kaynaklar: () => [kaynak("/api/ozet")],
  ciz() {
    baslik("");
    const o = oku1("/api/ozet");
    const takim = takimim();
    const one = o.canliMaclar[0] ?? o.siradakiMaclar[0];
    const benimCanli = takim && o.canliMaclar.find(m => m !== one && oynar(m, takim.id));
    const digerCanli = o.canliMaclar.filter(m => m !== one && m !== benimCanli);
    const siradaki = o.siradakiMaclar.filter(m => m !== one).slice(0, 3);
    const suren = o.turnuvalar.filter(t => t.durum !== "tamamlandi" && !t.kayitAcik);
    const biten = o.turnuvalar.filter(t => t.durum === "tamamlandi").slice(0, 2);
    const icerik = [
      benimCanli && bolum("Takımın sahada", null, takimSatiri(benimCanli, takim)),
      digerCanli.length > 0 && bolum("Şu an oynanıyor", canliEtiketi(), digerCanli.map(m => bilet(m))),
      siradaki.length > 0 && bolum("Sıradaki maçlar", null, siradaki.map(m => bilet(m))),
      (suren.length > 0 || biten.length > 0) && bolum("Turnuvalar", null,
        h("div", { style: { display: "grid", "grid-template-columns": "repeat(2, minmax(0, 1fr))", gap: "10px" } },
          suren.map((t, i) => genis(karo(t, asamasi(t)), suren.length % 2 === 1 && i === suren.length - 1)),
          biten.map(t => genis(karo(t, biteninYazisi(t)), true)))),
    ];
    if (!icerik.some(Boolean)) icerik.push(bos("Turnuva başlayınca maçlar, puan durumu ve krallıklar burada görünür."));
    return sayfaKur(anaAfis(one), icerik, "ana");
  },
};

function genis(el, evet) {
  if (evet) el.style.setProperty("grid-column", "span 2");
  if (evet) el.style.setProperty("height", "72px");
  if (evet) el.style.setProperty("padding", "11px 16px");
  return el;
}

function takimSatiri(m, takim) {
  const benimki = m.takim1.id === takim.id ? 1 : 2;
  const [ben, rakip] = benimki === 1 ? [m.takim1, m.takim2] : [m.takim2, m.takim1];
  const fark = (m.skor1 - m.skor2) * (benimki === 1 ? 1 : -1);
  return h("a", { class: "tek", href: `#/mac/${m.id}` }, egik(ben, 36),
    h("span", { class: "uzat" }, h("span", { class: "ana" }, ben.ad),
      h("span", { class: "ikinci kucuk" }, fark > 0 ? `${ben.ad} önde` : fark < 0 ? `${rakip.ad} önde` : "Berabere")),
    h("span", { class: "skor son", "data-izle": true }, skorYazisi(m)));
}

function anaAfis(m) {
  if (!m) {
    return h("div", { class: "afis", style: { height: "220px", color: "#ffffff" } },
      h("div", { class: "renk", style: { "--a": "#7c5cff", "--b": "#4524b8" } }), h("div", { class: "golge" }),
      h("div", { class: "cubuk" }, logo()),
      h("h1", { style: { position: "absolute", left: "20px", right: "20px", top: "92px" } }, "Şu an maç yok"),
      h("p", { class: "kalin", style: { position: "absolute", left: "20px", right: "20px", top: "130px" } }, "İlk maç belli olunca burada."));
  }
  const canli = m.durum === "canli";
  const yari = (takim, yon, yazi) => {
    const renk = rengi(takim.rozetRengi).y;
    return [
      kod(String(yazi), canli ? 136 : 96, {
        boyutlu: true, "data-izle": canli,
        style: { position: "absolute", [yon]: "0", width: "50%", "text-align": "center", top: canli ? "72px" : "92px", color: renk },
      }),
      h("span", { class: "kalin tek-satir", style: { position: "absolute", [yon]: "20px", top: "200px", width: "calc(50% - 45px)", "text-align": "center", color: renk } }, takim.ad),
    ];
  };
  const alt = !canli
    ? (m.tarih ? `${saat(m.tarih)} ${gun(m.tarih)}, ${cumle(m.turAdi)}` : `${cumle(m.turAdi)}, ${gun(m.tarih)}`)
    : m.brans === "espor" ? (seriBitti(m) ? `${cumle(m.turAdi)}, seri bitti` : `${macYeri(m)} oynanıyor`)
      : `${cumle(m.turAdi)}, ${m.sonDakika === null ? "oynanıyor" : canliAn(m)}`;
  return h("a", { href: `#/mac/${m.id}`, class: "afis", "data-anahtar": `a${m.id}${m.durum}`, style: { height: "312px", display: "block" },
    "aria-label": `${m.takim1.ad}, ${m.takim2.ad}: ${canli ? skorYazisi(m) : ""} ${alt}` },
  h("div", { class: "renk", renk: m.takim1.rozetRengi }),
  h("div", { class: "renk", renk: m.takim2.rozetRengi, style: { "clip-path": "polygon(58.5% 0, 100% 0, 100% 100%, 41.5% 100%)" } }),
  h("div", { class: "golge" }),
  h("div", { class: "cubuk" }, logo(), h("div", { class: "uzat" }),
    canli ? canliEtiketi() : h("span", { class: "hap", style: { height: "30px", "line-height": "30px", "font-weight": "700" } }, "Sıradaki maç")),
  yari(m.takim1, "left", canli ? m.skor1 : m.takim1.kisaltma),
  yari(m.takim2, "right", canli ? m.skor2 : m.takim2.kisaltma),
  h("div", { style: { position: "absolute", left: "16px", right: "16px", bottom: "40px", display: "flex", "justify-content": "center" } },
    h("span", { class: "hap", style: { "padding-right": "8px" } }, h("span", { class: "tek-satir" }, alt), ik("chevron-right", "k20"))));
}

// ---- Turnuvalar ----

const turnuvalar = {
  kaynaklar: () => [kaynak("/api/ozet")],
  ciz() {
    baslik("Turnuvalar");
    const liste = oku1("/api/ozet").turnuvalar;
    const suren = liste.filter(t => t.durum === "devamEdiyor");
    const baslayacak = liste.filter(t => t.durum === "hazirlaniyor" && !t.kayitAcik);
    const acik = liste.filter(t => t.kayitAcik);
    const biten = liste.filter(t => t.durum === "tamamlandi");
    const ust = h("header", { class: "kapak" }, h("div", { class: "cubuk" }, logo()),
      h("div", { class: "metin" }, h("h1", null, "Turnuvalar"),
        h("p", null, suren.length ? `${suren.length} turnuva sürüyor` : "Şu an süren turnuva yok")));
    return sayfaKur(ust, [
      suren.length > 0 && bolum("Sürenler", null, suren.map(t => karo(t, `${t.oyun.ad}, ${asamasi(t).toLocaleLowerCase("tr")}`))),
      baslayacak.length > 0 && bolum("Yakında", null, baslayacak.map(t => karo(t, `${t.oyun.ad}, ${gun(t.baslangicTarihi)}`))),
      acik.length > 0 && bolum("Kaydı açık", null, acik.map(t =>
        h("div", { class: "tek", style: { padding: "0 18px" } },
          h("span", { class: "uzat" }, h("span", { class: "ana" }, t.ad),
            h("span", { class: "ikinci kucuk" }, t.kontenjan === null
              ? `${t.oyun.ad}, ${t.takimSayisi} takım katıldı`
              : `${t.oyun.ad}, ${t.kontenjan} yerin ${iyelik(t.takimSayisi)} dolu`)),
          h("span", { class: "ikinci" }, ik(t.oyun.brans === "saha" ? "trophy" : "gamepad-2"))))),
      biten.length > 0 && bolum("Bitenler", null, biten.map(t => karo(t, biteninYazisi(t)))),
      liste.length === 0 && bos("Henüz turnuva yok."),
    ], "turnuvalar");
  },
};

// ---- Turnuva ----

const turnuvaYolu = id => `/api/turnuva/${id}`;

const turnuva = {
  kaynaklar: () => [kaynak(turnuvaYolu(rota.id))],
  ciz() {
    const v = oku1(turnuvaYolu(rota.id));
    const t = v.turnuva;
    baslik(t.ad);
    const lig = t.format === "lig";
    const secili = sekmeler.get(t.id) ?? "fikstur";
    const sekme = (ad, metin) => h("button", {
      type: "button", role: "tab", "aria-selected": String(secili === ad),
      onclick: () => { sekmeler.set(t.id, ad); ciz(); },
    }, metin);
    const ust = h("header", { class: "kapak", style: t.oyun.brans === "saha" ? { "--a": "#2e7d32", "--b": "#15491a" } : {} },
      h("div", { class: "cubuk" }, yuvarlak("chevron-left", "Geri", () => geri("#/turnuvalar"), "k24"), h("div", { class: "uzat" }),
        yuvarlak("share-2", "Paylaş", () => paylas(`${t.ad}: fikstür, sonuçlar ve krallıklar`, baglanti(`#/turnuva/${t.id}`)))),
      h("div", { class: "metin" }, h("h1", null, t.ad), h("p", { class: "tek-satir" }, `${t.oyun.ad}, ${lig ? "lig" : "eleme"}, ${t.takimSayisi} takım`)));
    return sayfaKur(ust, [
      h("div", { class: "segment", role: "tablist" }, sekme("fikstur", "Fikstür"), sekme("tablo", lig ? "Tablo" : "Ağaç"), sekme("krallik", "Krallıklar")),
      secili === "krallik" ? kralliklar(v) : secili === "tablo" ? (lig ? puanTablosu(v) : agac(v)) : fikstur(v),
    ], "turnuvalar");
  },
};

function fikstur(v) {
  const turlar = v.turlar.filter(t => t.maclar.length > 0);
  if (turlar.length === 0) return [bos(v.turnuva.kayitAcik ? "Kayıtlar sürüyor. Fikstür kayıtlar kapanınca oluşur." : "Fikstür henüz oluşmadı.")];
  const biten = turlar.filter(t => t.maclar.every(m => m.durum === "oynandi"));
  const acik = turlar.filter(t => !biten.includes(t));
  const simdi = acik.find(t => t.maclar.some(m => m.durum === "canli")) ?? acik[0];
  // Önce oynanan tur, sonra son sonuçlar, en altta ilerideki turlar.
  const sirali = [simdi, ...biten.slice().reverse(), ...acik.filter(t => t !== simdi)].filter(Boolean);
  return [
    v.turnuva.sampiyon && sampiyonKarti(v.turnuva),
    sirali.map(t => bolum(cumle(t.ad),
      t.maclar.some(m => m.durum === "canli") ? canliEtiketi() : biten.includes(t) && sagNot("bitti"),
      canliOnce(t.maclar).map(m => bilet(m)))),
  ];
}

const canliOnce = maclar => [...maclar.filter(m => m.durum === "canli"), ...maclar.filter(m => m.durum !== "canli")];

const sampiyonKarti = t => h("div", { class: "kral", style: { height: "88px" } }, ik("trophy"),
  kod(t.sampiyon.kisaltma, 56, { boyutlu: true }),
  h("span", null, h("span", { class: "kalin" }, "Şampiyon"), h("b", { style: { "font-size": "22px", "line-height": "26px" } }, t.sampiyon.ad)));

const isaretli = sayi => (sayi > 0 ? `+${sayi}` : sayi < 0 ? `−${-sayi}` : "0");

function puanTablosu(v) {
  const benim = takimim()?.id;
  const satirlar = v.puanDurumu ?? [];
  if (satirlar.length === 0) return bos("Puan durumu takımlar belli olunca görünür.");
  const baslikSatiri = [["Takım", "56%", "left"], ["Maç", "13%"], ["Av.", "15%"], ["Puan", "16%"]];
  const canli = v.turlar.some(t => t.maclar.some(m => m.durum === "canli"));
  const aciklama = [satirlar.some(s => s.takim.id === benim) && "Mor satır takip ettiğin takım.", canli && "Canlı maç bitince tabloya eklenir."];
  return h("div", { class: "sut", style: { gap: "10px" } },
    h("table", { class: "ptablo" },
      h("thead", null, h("tr", null, baslikSatiri.map(([ad, en, yon]) =>
        h("th", { scope: "col", style: { width: en, ...(yon && { "text-align": yon }) } }, ad)))),
      h("tbody", null, satirlar.map(s => h("tr", { class: s.takim.id === benim ? "benim" : "" },
        h("th", { scope: "row" }, h("span", { class: "kutu" }, egik(s.takim, 22), h("span", { class: "tek-satir" }, s.takim.ad))),
        h("td", null, s.oynanan), h("td", null, isaretli(s.averaj)),
        h("td", null, h("span", { class: "skor", style: { "font-size": "22px" } }, s.puan)))))),
    aciklama.some(Boolean) && not(aciklama.filter(Boolean).join(" ")));
}

const SVG = "http://www.w3.org/2000/svg";

function agac(v) {
  const turlar = v.turlar;
  if (turlar.length === 0) return bos("Ağaç, eşleşmeler belli olunca görünür.");
  const genislik = Math.min(document.documentElement.clientWidth, 480) - 32;
  const sutun = turlar.length;
  const ara = 20;
  // Üç tura kadar ekrana sığar; dört turda düğüm küçülmez, ağaç yana kayar.
  const en = Math.min(150, Math.max(96, Math.floor((genislik - (Math.min(sutun, 3) - 1) * ara) / Math.min(sutun, 3))));
  const x = tur => tur * (en + ara);
  const ilk = turlar[0].macSayisi;
  const pay = Math.max(0, 53 - ((ilk - 1) / 2) * 86); // Finalin üstündeki kupaya yer
  const y = (tur, sira) => pay + ((sira + 0.5) * 2 ** tur - 0.5) * 86;
  const boy = pay + ilk * 86 - 16;
  const toplam = x(sutun - 1) + en;

  const svg = document.createElementNS(SVG, "svg");
  for (const [ad, deger] of Object.entries({ width: toplam, height: boy, viewBox: `0 0 ${toplam} ${boy}`, fill: "none", "stroke-width": 2, "aria-hidden": "true" })) svg.setAttribute(ad, deger);
  const dugumler = [];
  turlar.forEach((tur, t) => {
    for (let i = 0; i < tur.macSayisi; i++) {
      const m = tur.maclar.find(a => a.eslesmeNo === i + 1);
      const konum = { left: `${x(t)}px`, top: `${y(t, i)}px`, width: `${en}px` };
      dugumler.push(m ? dugum(m, konum) : h("div", { class: "dugum", style: konum },
        [1, 2].map(() => h("div", { style: { "padding-left": "12px" } }, h("span", { class: "ikinci kucuk" }, "Belli değil")))));
      if (t + 1 < sutun) {
        const yol = document.createElementNS(SVG, "path");
        const orta = x(t) + en + ara / 2;
        yol.setAttribute("d", `M${x(t) + en} ${y(t, i) + 35}H${orta}V${y(t + 1, i >> 1) + 35}H${x(t + 1)}`);
        svg.append(yol);
      }
    }
  });

  const canli = turlar.flatMap(t => t.maclar).filter(m => m.durum === "canli");
  return [
    v.turnuva.sampiyon && sampiyonKarti(v.turnuva),
    h("div", { class: "agac-kap" },
      h("div", { class: "sat kucuk kalin", style: { gap: `${ara}px`, "margin-bottom": "10px", width: `${toplam}px` } },
        turlar.map(t => h("span", { style: { width: `${en}px`, flex: "none" } }, cumle(t.ad)))),
      h("div", { class: "agac", style: { height: `${boy}px`, width: `${toplam}px` } }, svg, dugumler,
        h("span", { style: { position: "absolute", left: `${x(sutun - 1) + en / 2 - 20}px`, top: `${y(sutun - 1, 0) - 53}px`, color: "var(--altin-koyu)" } }, ik("trophy", "k40")))),
    canli.length > 0 && bolum("Şimdi", canliEtiketi(), canli.map(m => bilet(m))),
  ];
}

function dugum(m, konum) {
  const kazanan = kazananNo(m);
  const satir = (takim, skor, kaybetti) => h("div", null, egik(takim, 20),
    h("span", { class: `skor${kaybetti ? " kaybeden" : ""}`, "data-izle": m.durum === "canli" }, skor ?? ""));
  return h("a", { class: `dugum${m.durum === "canli" ? " simdi" : ""}`, href: `#/mac/${m.id}`, style: konum,
    "aria-label": `${m.takim1.ad}, ${m.takim2.ad}${m.skor1 === null ? "" : `: ${skorYazisi(m)}`}` },
  satir(m.takim1, m.skor1, kazanan < 0), satir(m.takim2, m.skor2, kazanan > 0));
}

function kralliklar(v) {
  const tablo = kodu => v.kralliklar.find(k => k.kod === kodu)?.satirlar ?? [];
  const asist = new Map(tablo("A").map(s => [s.oyuncuId, s.deger]));
  const oyuncular = (kodu, yaz = String, ek = () => "") => tablo(kodu).map(s => ({
    sira: s.sira, ad: s.nick, takim: s.takim, takimAdi: s.takimAdi, deger: yaz(s.deger), not: `${s.macSayisi} maç${ek(s)}`,
  }));
  const saha = v.turnuva.oyun.brans === "saha";
  const secenekler = saha
    ? [["G", "Gol", () => oyuncular("G", String, s => (asist.get(s.oyuncuId) ? `, ${asist.get(s.oyuncuId)} asist` : ""))],
      ["A", "Asist", () => oyuncular("A")], ["MVP", "MVP", () => oyuncular("MVP")]]
    : [["K", "Kill", () => oyuncular("K")], ["KD", "K/D", () => oyuncular("KD", d => d.toFixed(2))],
      ["A", "Asist", () => oyuncular("A")],
      ["H", "Harita", () => (v.haritaOranlari ?? []).map(s => ({
        sira: s.sira, ad: s.takim.ad, takim: s.takim, takimAdi: "Harita kazanma oranı", deger: `%${s.yuzde}`, not: `${s.oynanan} haritada ${s.kazanilan} galibiyet`,
      }))],
      ["MVP", "MVP", () => oyuncular("MVP")]];
  const secili = secenekler.find(s => s[0] === yerel.krallik) ?? secenekler[0];
  const [kral, ...diger] = secili[2]();
  return [
    h("div", { class: "secimler" }, secenekler.map(([kodu, ad]) => h("button", {
      type: "button", class: "secim", "aria-pressed": String(kodu === secili[0]), onclick: () => { yerel.krallik = kodu; ciz(); },
    }, ad))),
    !kral ? bos(`Henüz ${secili[0] === "H" ? "harita oranı" : `${secili[1]} verisi`} yok. Biten maçların istatistikleri burada sıralanır.`)
      : h("div", { class: "sut", style: { gap: "10px" } },
        h("div", { class: "kral" }, ik("crown"),
          h("span", { class: "skor", style: { "font-size": `${kral.deger.length > 3 ? 72 : kral.deger.length > 2 ? 80 : 112}px` } }, kral.deger),
          h("span", null, h("b", null, kral.ad), h("span", { class: "kalin" }, kral.takimAdi), h("span", { style: { display: "block" } }, kral.not))),
        diger.length > 0 && h("ul", { class: "liste" }, diger.slice(0, 9).map(s => h("li", null,
          s.takim ? h("span", { class: "egik tk", renk: s.takim.rozetRengi }, h("span", { class: "skor", style: s.deger.length > 3 ? { "font-size": "22px" } : {} }, s.deger)) : egikBos(s.deger),
          h("span", { class: "uzat" }, h("span", { class: "ana" }, s.ad), h("span", { class: "ikinci kucuk" }, secili[0] === "H" ? s.not : s.takimAdi)),
          h("span", { class: "ikinci kalin" }, `${s.sira}.`))))),
  ];
}

// ---- Maç ----

const macYolu = id => `/api/mac/${id}`;
const skorBoyu = metin => (metin.length > 4 ? 64 : metin.length > 3 ? 82 : 104);

function sahne(m, orta, cubuk) {
  const kazanan = kazananNo(m);
  const yan = (takim, yon, kaybetti) => [
    h("div", { class: `renk ${yon}${kaybetti ? " yenik" : ""}`, renk: takim.rozetRengi }),
    h("div", { class: `kimlik ${yon}${kaybetti ? " yenik" : ""}`, renk: takim.rozetRengi }, kod(takim.kisaltma, 40), h("span", { class: "ad" }, takim.ad)),
  ];
  const [r1, k1] = yan(m.takim1, "sol", kazanan < 0);
  const [r2, k2] = yan(m.takim2, "sag", kazanan > 0);
  return h("div", { class: "sahne" }, r1, r2, h("div", { class: "cubuk" }, cubuk), k1, k2, h("div", { class: "orta" }, orta));
}

const sahneSkoru = m => [
  h("span", { class: "skor", "data-izle": true, style: { "font-size": `${skorBoyu(skorYazisi(m))}px` } }, skorYazisi(m)),
  h("span", { class: "alt" }, macYeri(m)),
];
const bittiHapi = () => h("span", { class: "hap", style: { height: "30px", padding: "0 13px", "font-weight": "700" } }, "Maç bitti");

function haritaListesi(m, olaylar, { yeniUstte = false } = {}) {
  const takimi = o => (o.takimId === m.takim1.id ? m.takim1 : m.takim2);
  const satirlar = olaylar.filter(o => o.tur === "harita").map((o, i) => h("li", { "data-anahtar": `o${o.id}` }, egik(takimi(o)),
    h("span", { class: "uzat" }, h("span", { class: "ana" }, o.haritaAdi), yeniUstte && h("span", { class: "ikinci kucuk" }, `${i + 1}. harita`)),
    h("span", { class: "skor son" }, `${o.skor1}–${o.skor2}`)));
  return yeniUstte ? satirlar.slice().reverse() : satirlar;
}

function oynananHarita(m) {
  if (m.durum !== "canli" || seriBitti(m)) return null;
  const no = haritaNo(m);
  const anlik = m.anlikSkor1 !== null && m.anlikSkor2 !== null;
  return h("li", null, egikBos(no), h("span", { class: "uzat" }, h("span", { class: "ana" }, no > 1 && no === m.seriUzunlugu ? "Karar haritası" : `${no}. harita`)),
    oynaniyor("Oynanıyor"), anlik && h("span", { class: "skor son", "data-izle": true }, `${m.anlikSkor1}–${m.anlikSkor2}`));
}

function golListesi(m, olaylar) {
  return olaylar.filter(o => o.tur === "gol").slice().reverse().map(o => {
    const takim = o.takimId === m.takim1.id ? m.takim1 : m.takim2;
    return h("li", { "data-anahtar": `o${o.id}` }, egik(takim),
      h("span", { class: "uzat" }, h("span", { class: "ana" }, o.oyuncu?.nick ?? "Gol"),
        o.asist ? h("span", { class: "ikinci kucuk" }, `Asist ${o.asist.nick}`) : !o.oyuncu && h("span", { class: "ikinci kucuk" }, takim.ad)),
      o.dakika !== null && h("span", { class: "skor son" }, `${o.dakika}’`));
  });
}

/** Haritalar ya da goller; gösterecek bir şey yoksa null. */
function olayBolumu(v) {
  const m = v.mac;
  if (m.brans === "saha") {
    const goller = golListesi(m, v.olaylar);
    if (goller.length === 0) return m.durum === "canli" ? bolum("Goller", null, bos("Henüz gol yok.")) : null;
    return bolum("Goller", null, h("ul", { class: "liste" }, goller));
  }
  const satirlar = [...haritaListesi(m, v.olaylar), oynananHarita(m)].filter(Boolean);
  return satirlar.length > 0 && bolum("Haritalar", null, h("ul", { class: "liste" }, satirlar));
}

/** Bu cihazın sakladığı oy; oylar silinmişse (sonuç geri alındı) geçersizdir. */
const benimOyum = (tur, macId, toplam) => (toplam > 0 ? depo.al(`${tur}.${macId}`) : null);

function kazananOyu(v) {
  const m = v.mac, t = v.taraftar;
  const oyum = benimOyum("oy", m.id, t.toplam);
  const y1 = t.yuzde1 ?? 50;
  const dolgu = Math.min(82, Math.max(18, t.toplam ? y1 + 3 : 50));
  const oyVer = takim => yurut("oy", async () => {
    const y = await gonder(`${macYolu(m.id)}/oy`, { takimId: takim.id }, { hedef: macYolu(m.id) });
    if (y.ok) depo.yaz(`oy.${m.id}`, takim.id);
    else bildir(y.mesaj);
  });
  const taraf = (takim, yon, yuzde, en) => {
    const benim = oyum === takim.id;
    const boy = yuzde === 50 || !t.toplam ? 36 : yuzde > 50 ? 42 : 32;
    const ad = en < 45 && takim.ad.length > 10 ? takim.kisaltma : takim.ad;
    return h(t.acik ? "button" : "span", {
      ...(t.acik && { type: "button", disabled: mesgul.has("oy"), "aria-pressed": String(benim), onclick: () => oyVer(takim) }),
      class: `y ${yon}`, "aria-label": t.acik && `${takim.ad}${t.toplam ? `, yüzde ${yuzde}` : ""}, oy ver`,
      style: { "--y": rengi(takim.rozetRengi).y, width: `${en}%` },
    }, h("span", { class: "skor", style: t.acik ? { "font-size": `${boy}px` } : {} }, t.toplam ? `%${yuzde}` : takim.kisaltma),
    t.acik && h("span", { class: "sat kucuk kalin", style: { gap: "5px" } }, benim && ik("check", "k16"), h("span", { class: "tek-satir" }, benim ? `Oyun ${ad}` : ad)));
  };
  return h("div", { class: `oy tk${t.acik ? " dugmeli" : ""}`, renk: m.takim2.rozetRengi },
    h("div", { class: "dolgu tk", renk: m.takim1.rozetRengi, style: { width: `${dolgu}%` } }),
    taraf(m.takim1, "sol", y1, dolgu - 3), taraf(m.takim2, "sag", 100 - y1, 100 - dolgu));
}

function takipDugmesi(v) {
  const m = v.mac;
  const benim = takimim();
  const izlenen = [m.takim1, m.takim2].find(t => t.id === benim?.id);
  if (izlenen) {
    return h("button", { type: "button", class: "dgm cizgili", "aria-pressed": "true", onclick: () => { takipEt(null); bildir(`${izlenen.ad} takipten çıktı.`); ciz(); } },
      ik("check", "k20"), h("span", { class: "tek-satir", style: { "line-height": "20px" } }, `${izlenen.ad} takipte`));
  }
  const oyum = benimOyum("oy", m.id, v.taraftar.toplam);
  const takim = oyum === m.takim2.id ? m.takim2 : m.takim1;
  return h("button", { type: "button", class: "dgm cizgili", onclick: () => { takipEt(takim); bildir(`${takim.ad} artık senin takımın. Maçları Takımım sayfasında.`); ciz(); } },
    ik("star", "k20"), h("span", { class: "tek-satir", style: { "line-height": "20px" } }, `${belirtme(takim.ad.length > 18 ? takim.kisaltma : takim.ad)} takip et`));
}

const mac = {
  kaynaklar: () => [kaynak(macYolu(rota.id))],
  ciz() {
    const v = oku1(macYolu(rota.id));
    const m = v.mac;
    baslik(`${m.takim1.kisaltma} ${m.skor1 === null ? "-" : skorYazisi(m)} ${m.takim2.kisaltma}`);
    const metin = m.durum === "planlandi"
      ? `${m.takim1.ad} - ${m.takim2.ad}, ${[gun(m.tarih), saat(m.tarih)].filter(Boolean).join(" ")}. Kim kazanır?`
      : `${m.takim1.ad} ${skorYazisi(m)} ${m.takim2.ad}${m.durum === "canli" ? " (canlı)" : ""}. ${m.turnuvaAdi}, ${cumle(m.turAdi)}`;
    const url = baglanti(`#/mac/${m.id}`);
    const cubuk = orta => [yuvarlak("chevron-left", "Geri", () => geri("#/"), "k24"), h("div", { class: "uzat" }, orta), yuvarlak("share-2", "Paylaş", () => paylas(metin, url))];
    if (m.durum === "planlandi") return sayfaKur(macOnceAfis(m, cubuk()), macOnce(v), "ana");
    if (m.durum === "canli") return sayfaKur(sahne(m, sahneSkoru(m), cubuk(canliEtiketi())), macCanli(v), "ana");
    return sayfaKur(sahne(m, sahneSkoru(m), cubuk(bittiHapi())), [...macSonra(v), paylasDugmesi(metin, url)], "ana");
  },
};

function macOnceAfis(m, cubuk) {
  const y1 = rengi(m.takim1.rozetRengi).y, y2 = rengi(m.takim2.rozetRengi).y;
  const kodYazisi = (takim, pay) => kod(takim.kisaltma, 112, { boyutlu: true, style: { display: "block", margin: pay } });
  return h("div", { class: "afis", style: { height: "340px" } },
    h("div", { class: "renk", renk: m.takim1.rozetRengi }),
    h("div", { class: "renk", renk: m.takim2.rozetRengi, style: { "clip-path": "polygon(0 66%, 100% 42%, 100% 100%, 0 100%)" } }),
    h("div", { class: "golge" }), h("div", { class: "cubuk" }, cubuk),
    h("div", { style: { position: "absolute", left: "20px", right: "20px", top: "68px", color: y1 } },
      h("div", { class: "kalin tek-satir", style: { "line-height": "18px" } }, m.takim1.ad), kodYazisi(m.takim1, "4px 0 0 -2px")),
    h("div", { style: { position: "absolute", left: "116px", right: "20px", top: "180px", color: y2, "text-align": "right" } },
      h("div", { class: "kalin tek-satir", style: { "line-height": "18px", "margin-left": "40px" } }, m.takim2.ad), kodYazisi(m.takim2, "4px -2px 0 0")),
    m.tarih && h("span", { class: "sut", style: { position: "absolute", left: "20px", top: "212px", width: "84px", height: "84px", "border-radius": "50%", background: "#110d1c", color: "#ffffff", "box-shadow": "0 0 0 2px rgba(255,255,255,.12)", "align-items": "center", "justify-content": "center", gap: "5px" } },
      h("span", { class: "skor", style: { "font-size": "32px" } }, saat(m.tarih)), h("span", { class: "kucuk", style: { "line-height": "14px" } }, gun(m.tarih))));
}

function macOnce(v) {
  const m = v.mac, e = v.endeks, ai = v.aiTahmin;
  const oyum = benimOyum("oy", m.id, v.taraftar.toplam);
  const favori = e.favoriTakimId === m.takim1.id ? 1 : e.favoriTakimId === m.takim2.id ? 2 : 0;
  const f = favori === 2 ? { takim: m.takim2, yuzde: e.yuzde2, puan: e.puan2, oran: e.oran2 } : { takim: m.takim1, yuzde: e.yuzde1, puan: e.puan1, oran: e.oran1 };
  const aiSkor = ai && (ai.skor1 === ai.skor2 ? `Berabere ${ai.skor1}–${ai.skor2}`
    : ai.skor1 > ai.skor2 ? `${m.takim1.kisaltma} ${ai.skor1}–${ai.skor2}` : `${m.takim2.kisaltma} ${ai.skor2}–${ai.skor1}`);
  return [
    bolum("Kim kazanır?", v.taraftar.toplam > 0 && sagNot(`${v.taraftar.toplam} oy`), kazananOyu(v),
      not(oyum ? "Fikrin değişirse maç başlayana kadar diğer tarafa dokun." : "Kazanacağını düşündüğün takıma dokun.")),
    bolum("Lobi endeksi", null, h("div", { class: "sat", style: { gap: "16px" } },
      h("span", { class: "skor", style: { "font-size": "56px", color: favori ? okunurRenk(f.takim.rozetRengi) : "var(--metin)" } }, `%${f.yuzde}`),
      h("div", { class: "uzat" }, h("div", { class: "kalin tek-satir", style: { "font-size": "16px" } }, favori ? `Favori ${f.takim.ad}` : "Güçler denk"),
        h("div", { class: "ikinci kucuk" }, favori ? `Endeks ${f.puan}, oran ${f.oran.toFixed(2)}` : `İki takımın endeksi de ${f.puan}`)))),
    ai && bolum("AI ne diyor?", null, h("div", { class: "sut", style: { "border-radius": "22px", padding: "16px 18px", gap: "8px", background: "linear-gradient(150deg, #7049f2, #4524b8)", color: "#ffffff" } },
      h("div", { class: "sat", style: { "justify-content": "space-between" } }, h("span", { class: "skor", style: { "font-size": "32px" } }, aiSkor), ik("sparkles")),
      ai.gerekce && h("p", null, ai.gerekce))),
    takipDugmesi(v),
  ];
}

const TEPKILER = [["🔥", "Ateş"], ["😮", "Şaşkın"], ["😂", "Gülme"], ["👏", "Alkış"]];

function macCanli(v) {
  const m = v.mac, t = v.taraftar;
  const tepkiVer = emoji => yurut(`tepki${emoji}`, async () => {
    const y = await gonder(`${macYolu(m.id)}/tepki`, { emoji }, { hedef: macYolu(m.id) });
    if (!y.ok && y.durum !== 429) bildir(y.mesaj); // Hızlı dokunuşların fazlası sessizce sayılmaz.
  });
  const yayin = /^https?:\/\//i.test(v.yayinBaglantisi ?? "") ? v.yayinBaglantisi : null;
  return [
    olayBolumu(v),
    h("div", { class: "sat", style: { gap: "8px" } }, TEPKILER.map(([emoji, ad]) => {
      const sayi = v.tepkiler[emoji] ?? 0;
      return h("button", { type: "button", class: "tepki", "aria-label": `${ad} tepkisi, ${sayi}`, disabled: mesgul.has(`tepki${emoji}`), onclick: () => tepkiVer(emoji) },
        h("span", { "aria-hidden": "true" }, emoji), h("b", { "data-izle": true, style: { font: "inherit", display: "inline-block" } }, sayi));
    })),
    t.toplam > 0 && bolum("Taraftar ne dedi?", sagNot(`${t.toplam} oy, oylama kapandı`), kazananOyu(v)),
    yayin && h("a", { class: "dgm", href: yayin, target: "_blank", rel: "noopener noreferrer" }, ik("monitor-play", "k20"), "Yayını izle"),
  ];
}

function macSonra(v) {
  const m = v.mac;
  const takimi = id => (id === m.takim1.id ? m.takim1 : id === m.takim2.id ? m.takim2 : null);
  const mvpTakimi = v.mvp && takimi(v.mvp.takimId);
  const bilenler = v.kimBildi && [["Endeks", v.kimBildi.endeks], ["AI", v.kimBildi.ai], ["Taraftar", v.kimBildi.taraftar]].filter(b => b[1]);
  return [
    v.mvp && bolum("Resmi MVP", null, h("div", { class: "tek", style: { "min-height": "84px" } },
      mvpTakimi ? egik(mvpTakimi, 36) : egikBos("MVP"),
      h("span", { class: "uzat" }, h("b", { class: "tek-satir", style: { font: "800 24px/26px Archivo", "font-stretch": "78%", display: "block" } }, v.mvp.nick),
        v.mvp.istatistikler.length > 0 && h("span", { class: "sat", style: { gap: "14px", "margin-top": "8px" } }, v.mvp.istatistikler.map(i =>
          h("span", { class: "sat", style: { gap: "5px" } }, h("span", { class: "skor", style: { "font-size": "21px" } }, i.deger), sagNot(i.ad.toLocaleLowerCase("tr")))))),
      ik("medal", "k28"))),
    mvpOylamasi(v),
    olayBolumu(v),
    bilenler?.length > 0 && bolum("Kim bildi?", null, h("ul", { class: "liste" }, bilenler.map(([ad, b]) => h("li", null,
      takimi(b.takimId) ? egik(takimi(b.takimId)) : egikBos("="), h("span", { class: "uzat ana" }, ad),
      h("span", { class: "sat kalin", style: { gap: "6px", color: b.bildi ? "var(--olumlu)" : "var(--metin-2)" } }, ik(b.bildi ? "check" : "x", "k18"), b.bildi ? "Bildi" : "Bilemedi"))))),
    v.aiOzet && bolum("Spikerin özeti", null, h("p", null, v.aiOzet)),
  ];
}

function mvpOylamasi(v) {
  const m = v.mac, toplam = v.mvpOylamasi.toplam;
  if (!v.mvpOylamasi.acik || v.kadro1.length + v.kadro2.length === 0) return null;
  const oyum = benimOyum("mvp", m.id, toplam);
  const oyVer = id => yurut("mvp", async () => {
    const y = await gonder(`${macYolu(m.id)}/mvp-oy`, { oyuncuId: id }, { hedef: macYolu(m.id) });
    if (y.ok) depo.yaz(`mvp.${m.id}`, id);
    else bildir(y.mesaj);
  });
  const kadro = (takim, oyuncular) => h("div", { class: "sut", style: { gap: "8px", "min-width": "0" } }, h("span", { class: "kucuk kalin ikinci tek-satir" }, takim.ad),
    oyuncular.map(o => h("button", { type: "button", class: "mvp-oy", "aria-pressed": String(o.id === oyum), disabled: mesgul.has("mvp"), onclick: () => oyVer(o.id) },
      h("i", { style: { width: `${o.mvpYuzde ?? 0}%` } }), h("span", null, o.id === oyum && ik("check", "k16"), h("span", { class: "tek-satir" }, o.nick)),
      h("span", null, toplam > 0 && `%${o.mvpYuzde ?? 0}`))));
  return bolum("Taraftarın MVP’si", toplam > 0 && sagNot(`${toplam} oy`),
    h("div", { style: { display: "grid", "grid-template-columns": "repeat(2, minmax(0, 1fr))", gap: "8px" } }, kadro(m.takim1, v.kadro1), kadro(m.takim2, v.kadro2)),
    not(oyum ? "Oyunu istediğin zaman değiştirebilirsin." : "Bir oyuncuya dokun, oyunu ver."));
}

// ---- Takımım ----

const takimSecimi = () => yerel.sec || !takimim();
/** Takım adları özette yok; seçim ekranı turnuvaları tek tek okur. */
const secilebilir = o => o.turnuvalar.filter(t => !t.kayitAcik && t.takimSayisi > 0).slice(0, 6);

const takimSayfasi = {
  kaynaklar() {
    const liste = [kaynak("/api/ozet")];
    const o = oku1("/api/ozet");
    if (!o) return liste;
    const t = !takimSecimi() && takimTurnuvasi(o, takimim());
    return [...liste, ...(t ? [t] : secilebilir(o)).map(x => kaynak(turnuvaYolu(x.id)))];
  },
  ciz() {
    baslik("Takımım");
    const o = oku1("/api/ozet");
    const t = !takimSecimi() && takimTurnuvasi(o, takimim());
    return t ? takimProfili(oku1(turnuvaYolu(t.id)), takimim()) : takimSec(o);
  },
};

function takimSec(o) {
  const gruplar = secilebilir(o).map(t => {
    const v = oku1(turnuvaYolu(t.id));
    const takimlar = new Map([
      ...(v.puanDurumu ?? []).map(s => s.takim), ...v.turlar.flatMap(x => x.maclar.flatMap(m => [m.takim1, m.takim2])),
    ].map(x => [x.id, x]));
    return { t, takimlar: [...takimlar.values()].sort((a, b) => a.ad.localeCompare(b.ad, "tr")) };
  }).filter(g => g.takimlar.length > 0);
  const benim = takimim();
  const ust = h("header", { class: "kapak" }, h("div", { class: "cubuk" }, benim && yerel.sec ? yuvarlak("chevron-left", "Vazgeç", () => { yerel.sec = false; ciz(); }, "k24") : logo()),
    h("div", { class: "metin" }, h("h1", null, "Takımını seç"), h("p", null, "Maçları ve sonuçları burada toplansın.")));
  return sayfaKur(ust, [
    gruplar.length === 0 && bos("Takımlar turnuva başlayınca burada görünür."),
    gruplar.map(({ t, takimlar }) => bolum(t.ad, sagNot(t.oyun.ad), h("div", { class: "liste" }, takimlar.map(x =>
      h("a", { href: "#/takimim", onclick: olay => { olay.preventDefault(); takipEt(x); yerel.sec = false; scrollTo(0, 0); ciz(); hemenYokla(); } },
        egik(x), h("span", { class: "uzat" }, h("span", { class: "ana" }, x.ad)), x.id === benim?.id ? ik("check", "k20") : h("span", { class: "ikinci" }, ik("star", "k20"))))))),
  ], "takimim");
}

function takimProfili(v, kayitli) {
  const t = v.turnuva;
  const maclar = v.turlar.flatMap(x => x.maclar).filter(m => oynar(m, kayitli.id));
  const satir = v.puanDurumu?.find(s => s.takim.id === kayitli.id);
  // Ad ya da renk bilgisayarda değişmiş olabilir.
  const takim = satir?.takim ?? maclar.map(m => (m.takim1.id === kayitli.id ? m.takim1 : m.takim2))[0] ?? kayitli;
  const y = rengi(takim.rozetRengi).y;
  const canli = maclar.filter(m => m.durum === "canli");
  const siradaki = maclar.filter(m => m.durum === "planlandi").slice(0, 2);
  const oynanan = maclar.filter(m => m.durum === "oynandi").slice().reverse();
  const goster = (sol, sag) => h("div", { style: { position: "absolute", right: "18px", top: "96px", "text-align": "right", "max-width": "150px" } },
    h("span", { class: "skor", style: { "font-size": "60px", display: "block" } }, sol), h("span", { class: "kucuk kalin", style: { display: "block", "margin-top": "10px" } }, sag));
  const ust = h("header", { class: "afis", style: { height: "260px", color: y } },
    h("div", { class: "renk", renk: takim.rozetRengi }),
    h("div", { class: "renk", style: { "--a": "#110d1c", "--b": "#110d1c", opacity: ".28", "clip-path": "polygon(72% 0, 100% 0, 100% 100%, 50% 100%)" } }),
    h("div", { class: "cubuk" }, h("h2", null, "Takımım"), h("div", { class: "uzat" }), yuvarlak("refresh-cw", "Takımı değiştir", () => { yerel.sec = true; scrollTo(0, 0); ciz(); hemenYokla(); })),
    kod(takim.kisaltma, 116, { boyutlu: true, style: { position: "absolute", left: "14px", top: "78px" } }),
    h("div", { class: "kalin tek-satir", style: { position: "absolute", left: "16px", right: "170px", top: "188px", "font-size": "18px" } }, takim.ad),
    satir ? goster(`${satir.sira}.`, [`${t.ad},`, h("br"), `${satir.puan} puan`]) : elemeDurumu(t, takim, maclar, goster));
  return sayfaKur(ust, [
    canli.length > 0 && bolum("Şimdi", null, canli.map(m => bilet(m, { an: "canlı", nabiz: true }))),
    siradaki.length > 0 && bolum("Sıradaki", null, siradaki.map(m => bilet(m))),
    oynanan.length > 0 && bolum("Son maçları", null, h("ul", { class: "liste" }, oynanan.slice(0, 5).map(m => sonMac(m, takim.id)))),
    takimIstatistigi(v, takim),
    maclar.length === 0 && bos("Bu takımın henüz maçı yok."),
  ], "takimim");
}

function elemeDurumu(t, takim, maclar, goster) {
  if (t.sampiyon?.id === takim.id) return goster("1.", [`${t.ad},`, h("br"), "şampiyon"]);
  const son = maclar[maclar.length - 1];
  if (!son) return null;
  const kazandi = (son.takim1.id === takim.id ? 1 : -1) === kazananNo(son);
  const galibiyet = maclar.filter(m => (m.takim1.id === takim.id ? 1 : -1) === kazananNo(m)).length;
  return goster(`${galibiyet}G`, [`${t.ad},`, h("br"), son.durum === "oynandi" && !kazandi ? `${cumle(son.turAdi).toLocaleLowerCase("tr")}${/\d$/.test(son.turAdi) ? "’da" : "de"} elendi` : cumle(son.turAdi).toLocaleLowerCase("tr")]);
}

function sonMac(m, takimId) {
  const ilk = m.takim1.id === takimId;
  const [ben, o] = ilk ? [m.skor1, m.skor2] : [m.skor2, m.skor1];
  const rakip = ilk ? m.takim2 : m.takim1;
  const [harf, ad, sinif] = ben > o ? ["G", "Galibiyet", " g"] : ben < o ? ["M", "Mağlubiyet", ""] : ["B", "Beraberlik", ""];
  return h("li", null, egik(rakip), h("span", { class: "uzat" }, h("span", { class: "ana" }, rakip.ad), h("span", { class: "ikinci kucuk" }, cumle(m.turAdi))),
    h("span", { class: "skor son" }, `${ben}–${o}`), h("span", { class: `sonuc-harf${sinif}`, "aria-label": ad }, harf));
}

function takimIstatistigi(v, takim) {
  const tablo = kodu => (v.kralliklar.find(k => k.kod === kodu)?.satirlar ?? []).filter(s => s.takim?.id === takim.id);
  const saha = v.turnuva.oyun.brans === "saha";
  const ikincil = new Map(tablo(saha ? "A" : "KD").map(s => [s.oyuncuId, s.deger]));
  const satirlar = tablo(saha ? "G" : "K").slice(0, 5);
  return satirlar.length > 0 && bolum(saha ? "Golcüleri" : "En çok kill", null, h("ul", { class: "liste" }, satirlar.map(s => {
    const ek = ikincil.get(s.oyuncuId);
    return h("li", null, egikYazi(takim.rozetRengi, s.deger), h("span", { class: "uzat" }, h("span", { class: "ana" }, s.nick),
      ek > 0 && h("span", { class: "ikinci kucuk" }, saha ? `${ek} asist` : `K/D ${ek.toFixed(2)}`)));
  })));
}

// ---- Kayıt ve davet ----

const RENKLER = ["#FF8A65", "#E53935", "#FDD835", "#8BC34A", "#00897B", "#1E88E5", "#5E35B1", "#C2185B", "#78909C", "#F5F5F5"];
const DAVET = "/api/takim-davet";

function takimAfisi({ ad, kisaltma, rozetRengi }, turnuvaAdi, davet) {
  return h("header", { class: "afis", style: { height: davet ? "276px" : "240px", color: rengi(rozetRengi).y } },
    h("div", { class: "renk", renk: rozetRengi }),
    h("div", { class: "renk", style: { "--a": "#ffffff", "--b": "#ffffff", opacity: ".2", "clip-path": "polygon(70% 0, 100% 0, 100% 100%, 48% 100%)" } }),
    h("div", { class: "cubuk" }, logo(), h("div", { class: "uzat" }), h("span", { class: "hap" }, turnuvaAdi)),
    kod(kisaltma || "ABC", 104, { boyutlu: true, style: { position: "absolute", left: "15px", top: "74px", ...(!kisaltma && { opacity: ".35" }) } }),
    h("div", { style: { position: "absolute", left: "17px", top: "172px", right: "17px" } },
      davet ? h("h1", { style: { "font-size": "26px", "line-height": "28px", display: "-webkit-box", "-webkit-box-orient": "vertical", "-webkit-line-clamp": "2", overflow: "hidden", "max-width": "300px", "text-wrap": "balance" } }, davet)
        : h("div", { class: "kalin tek-satir", style: { "font-size": "18px" } }, ad || "Takımının adı")));
}

/** Bu telefondan yapılan başvurunun davet anahtarı; sayfa yeniden açılınca kadro oradan izlenir. */
const basvurum = () => depo.al(`basvuru.${K}`);

function yeniBasvuru() {
  depo.sil(`basvuru.${K}`);
  yerel = {};
  scrollTo(0, 0);
  ciz();
  hemenYokla();
}

const kayit = {
  kaynaklar: () => (basvurum() ? [kaynak(DAVET, basvurum())] : [kaynak("/api/kayit")]),
  ciz: () => (basvurum() ? basvuruTamam(oku1(DAVET, basvurum())) : kayitFormu(oku1("/api/kayit"))),
};

function kisaltmaOner(ad) {
  const kelimeler = ad.trim().split(/\s+/).filter(Boolean);
  const harfler = kelimeler.length > 1 ? kelimeler.map(k => k[0]).join("") : (kelimeler[0] ?? "").slice(0, 3);
  return harfler.slice(0, 4).toLocaleUpperCase("tr");
}

function kayitFormu(v) {
  baslik(v.turnuvaAdi);
  yerel.renk ??= RENKLER[0];
  yerel.ad ??= "";
  yerel.kisa ??= "";
  const kaldi = v.kalanYer > 0 ? `${v.kalanYer} yer kaldı.` : "Kontenjan doldu; yer açılırsa organizatör seni alabilir.";
  const tanim = `${v.oyun.ad}, ${v.format === "lig" ? "lig" : "eleme"}, ${v.kontenjan} takım.`;
  const ust = takimAfisi({ ad: yerel.ad, kisaltma: yerel.kisa.toLocaleUpperCase("tr"), rozetRengi: yerel.renk }, v.turnuvaAdi);
  if (!v.acik) {
    return sayfaKur(h("header", { class: "kapak" }, h("div", { class: "cubuk" }, logo()), h("div", { class: "metin" }, h("h1", null, v.turnuvaAdi), h("p", null, tanim))), [
      h("div", null, h("h1", null, "Kayıtlar kapandı"), h("p", { class: "ikinci", style: { "margin-top": "4px" } }, v.kapaliNedeni)),
      h("button", { type: "button", class: "dgm", disabled: true }, "Takımı kaydet"),
      not("Katılmak istiyorsan organizatörle konuş."),
    ]);
  }
  const kaydet = olay => {
    olay.preventDefault();
    yerel.hata = !yerel.ad.trim() ? "Takımının adını yaz." : !yerel.kisa.trim() ? "Takımının kısaltmasını yaz." : null;
    if (yerel.hata) { ciz(); return; }
    yurut("kaydet", async () => {
      const y = await gonder("/api/kayit", { takimAdi: yerel.ad, kisaltma: yerel.kisa.toLocaleUpperCase("tr"), rozetRengi: yerel.renk });
      if (y.ok) { depo.yaz(`basvuru.${K}`, y.json.davetAnahtari); scrollTo(0, 0); }
      else yerel.hata = y.mesaj;
    });
  };
  const bekliyor = mesgul.has("kaydet");
  return h("form", { class: "tel", onsubmit: kaydet, novalidate: true }, ust, h("main", { class: "sayfa" },
    h("div", null, h("h1", null, "Takımını yaz"), h("p", { class: "ikinci", style: { "margin-top": "4px" } }, `${tanim} ${kaldi}`)),
    h("div", { class: "sat", style: { gap: "10px", "align-items": "flex-end" } },
      h("div", { class: "uzat" }, h("label", { class: "etiket", for: "ta" }, "Takım adı"),
        h("input", { class: "alan", id: "ta", maxlength: 50, autocomplete: "off", deger: yerel.ad, oninput: o => { yerel.ad = o.target.value; yerel.hata = null; if (!yerel.kisaElle) yerel.kisa = kisaltmaOner(yerel.ad); ciz(); } })),
      h("div", { style: { width: "112px" } }, h("label", { class: "etiket", for: "ks" }, "Kısaltma"),
        h("input", { class: "alan", id: "ks", maxlength: 5, autocomplete: "off", autocapitalize: "characters", deger: yerel.kisa, oninput: o => { yerel.kisa = o.target.value; yerel.kisaElle = yerel.kisa !== ""; yerel.hata = null; ciz(); } }))),
    h("div", null, h("span", { class: "etiket", style: { "margin-bottom": "12px" } }, "Takım rengi"),
      h("div", { class: "renkler" }, RENKLER.map((renk, i) => h("button", { type: "button", class: "renk-sec", "aria-label": `Renk ${i + 1}`, "aria-pressed": String(yerel.renk === renk),
        style: { "--r": renk, color: rengi(renk).y }, onclick: () => { yerel.renk = renk; ciz(); } }, yerel.renk === renk && ik("check"))))),
    h("div", { class: "uzat" }),
    h("div", { class: "sut", style: { gap: "10px" } }, hataYazisi(yerel.hata),
      h("button", { type: "submit", class: "dgm", disabled: bekliyor }, bekliyor ? "Kaydediliyor" : "Takımı kaydet"),
      h("p", { class: "ikinci kucuk", style: { "text-align": "center" } }, "Sonra oyuncularını çağıracağın bağlantıyı alırsın."))));
}

const doluluk = v => h("div", { class: "doluluk", "aria-hidden": "true" }, Array.from({ length: v.kadroSiniri }, (_, i) => h("i", { class: i < v.kadro.length ? "dolu" : "" })));

function kadroBolumu(v, bosMetni) {
  const kisi = v.kadro.length;
  return bolum("Kadro", sagNot(kisi === 0 ? `${v.bosYer} yer boş` : v.bosYer === 0 ? `${kisi} kişi, kadro tamam` : `${kisi} kişi var, ${v.bosYer} yer boş`), doluluk(v),
    kisi === 0 ? not(bosMetni) : h("ul", { class: "liste" }, v.kadro.map(o =>
      h("li", { style: { "min-height": "48px", padding: "0 18px" } }, h("span", { class: "uzat ana" }, o.nick), o.rol && sagNot(o.rol)))));
}

function basvuruTamam(v) {
  baslik(v.takim.ad);
  const anahtar = basvurum();
  const url = baglanti("#/takim", anahtar);
  const [ad, metin] = {
    onaylandi: ["Turnuvadasınız", `Organizatör ${belirtme(v.takim.ad)} onayladı. Maçları takip bağlantısından izle.`],
    reddedildi: ["Başvurun kabul edilmedi", "Ayrıntı için organizatörle konuş."],
  }[v.durum] ?? ["Takımın kaydedildi", "Organizatör onaylayınca turnuvadasın. Şimdi oyuncularını çağır."];
  const davetMetni = `${v.takim.ad} seni ${v.turnuvaAdi} kadrosuna çağırıyor. Bağlantıya gir, adını yaz:`;
  return sayfaKur(takimAfisi(v.takim, v.turnuvaAdi), [
    h("div", null, h("h1", null, ad), h("p", { class: "ikinci", style: { "margin-top": "4px" } }, metin)),
    v.acik && bolum("Davet bağlantısı", null, h("div", { class: "sat", style: { gap: "14px" } },
      h("img", { class: "karekod", alt: "Davet bağlantısının karekodu", src: `${DAVET}/qr?k=${encodeURIComponent(anahtar)}&adres=${encodeURIComponent(location.origin)}` }),
      h("p", { class: "uzat ikinci" }, "Okutan ya da bağlantıya giren oyuncu kendini kadroya ekler."))),
    v.acik && h("div", { class: "sut", style: { gap: "10px" } }, paylasDugmesi(davetMetni, url),
      h("button", { type: "button", class: "dgm cizgili", onclick: () => kopyala(url) }, ik("copy", "k20"), "Bağlantıyı kopyala"),
      v.bosYer > 0 && h("a", { class: "yalin", style: { "justify-content": "center", margin: "0" }, href: url }, "Kendini de kadroya ekle")),
    kadroBolumu(v, "Henüz kimse katılmadı. Bu sayfayı kaybetme, kadroyu buradan izlersin."),
    h("button", { type: "button", class: "yalin", style: { "justify-content": "center" }, onclick: yeniBasvuru },
      v.durum === "reddedildi" ? "Yeniden başvur" : "Başka bir takım kaydet"),
  ]);
}

const takimDaveti = {
  kaynaklar: () => [kaynak(DAVET)],
  ciz() {
    const v = oku1(DAVET);
    baslik(v.takim.ad);
    const ust = metin => takimAfisi(v.takim, v.turnuvaAdi, metin);
    const kapali = {
      onaylandi: ["Takım turnuvada", "Organizatör onayladı. Kadroyu artık yalnızca organizatör değiştirebilir."],
      reddedildi: ["Başvuru kabul edilmedi", "Bu takım turnuvaya alınmadı. Ayrıntı için organizatörle konuş."],
    }[v.durum];
    if (kapali) {
      return sayfaKur(ust(`${v.takim.ad}, ${v.turnuvaAdi}`), [h("div", null, h("h1", null, kapali[0]), h("p", { class: "ikinci", style: { "margin-top": "4px" } }, kapali[1])), kadroBolumu(v, "Kadroda kimse yok.")]);
    }
    return v.durum === "davet" ? davetKabul(v, ust) : kadroyaKatil(v, ust);
  },
};

function davetKabul(v, ust) {
  const katil = () => yurut("katil", async () => {
    const y = await gonder("/api/davet/katil", undefined, { hedef: DAVET });
    yerel.hata = y.ok ? null : y.mesaj;
    if (y.ok) bildir("Katılımın organizatöre iletildi.");
  });
  const bekliyor = mesgul.has("katil");
  return sayfaKur(ust(`${v.takim.ad}, turnuvaya davetlisiniz`), [
    h("p", { class: "ikinci" }, `${v.turnuvaAdi}: ${v.oyun.ad}, ${v.formatAdi.toLocaleLowerCase("tr")}. Kabul edince organizatör onaylar, bu bağlantıdan yeni oyuncu da eklenir.`),
    h("div", { class: "sut", style: { gap: "10px" } }, hataYazisi(yerel.hata),
      h("button", { type: "button", class: "dgm", disabled: bekliyor, onclick: katil }, !bekliyor && ik("check", "k20"), bekliyor ? "Gönderiliyor" : "Katılıyoruz")),
    kadroBolumu(v, "Kayıtlı oyuncu yok; kabul edince eklersiniz."),
  ]);
}

function kadroyaKatil(v, ust) {
  const nickim = depo.al(`katildi.${K}`);
  const kadroda = nickim && !yerel.yeni && v.kadro.some(o => o.nick === nickim);
  yerel.nick ??= "";
  const katil = olay => {
    olay.preventDefault();
    if (!yerel.nick.trim()) { yerel.hata = "Oyundaki adını yaz."; ciz(); return; }
    yurut("kadro", async () => {
      const nick = yerel.nick.trim();
      const y = await gonder(DAVET, { nick, rol: yerel.rol ?? null }, { hedef: DAVET });
      if (!y.ok) { yerel.hata = y.mesaj; return; }
      depo.yaz(`katildi.${K}`, nick);
      yerel = {};
      bildir("Kadroya katıldın.");
    });
  };
  const bekliyor = mesgul.has("kadro");
  let form;
  if (kadroda) {
    form = [
      h("div", { class: "sat", style: { gap: "14px" } }, h("span", { class: "yvr", style: { background: "var(--olumlu)", color: "#0c2417" } }, ik("check", "k24")),
        h("div", { class: "uzat" }, h("h1", { class: "tek-satir" }, `Kadrodasın, ${nickim}`), h("p", { class: "ikinci" }, "Organizatör onaylayınca turnuvadasınız."))),
      v.bosYer > 0 && h("button", { type: "button", class: "dgm cizgili", onclick: () => { yerel = { yeni: true }; ciz(); } }, ik("plus", "k20"), "Başka oyuncu ekle"),
    ];
  } else if (v.bosYer === 0) {
    form = [
      h("div", null, h("h1", null, "Kadro dolu"), h("p", { class: "ikinci", style: { "margin-top": "4px" } }, `${v.oyun.ad} takımlarında en fazla ${v.kadroSiniri} oyuncu olabilir. Yer açılması için kaptanla konuş.`)),
      h("button", { type: "button", class: "dgm", disabled: true }, "Kadroya katıl"),
    ];
  } else {
    const rol = (deger, metin) => h("button", { type: "button", class: "secim", "aria-pressed": String((yerel.rol ?? null) === deger), onclick: () => { yerel.rol = deger; ciz(); } }, metin);
    form = h("form", { class: "sut", style: { gap: "22px" }, onsubmit: katil, novalidate: true },
      h("div", null, h("label", { class: "etiket", for: "nk" }, "Oyundaki adın"),
        h("input", { class: "alan", id: "nk", placeholder: "Nick", maxlength: 50, autocomplete: "off", autocapitalize: "off", spellcheck: "false", "aria-invalid": yerel.hata && "true", deger: yerel.nick, oninput: o => { yerel.nick = o.target.value; yerel.hata = null; ciz(); } }),
        hataYazisi(yerel.hata)),
      v.roller.length > 0 && h("div", null, h("span", { class: "etiket" }, "Rolün"), h("div", { class: "secimler" }, v.roller.map(r => rol(r, r)), rol(null, "Belirtmek istemiyorum"))),
      h("button", { type: "submit", class: "dgm", disabled: bekliyor }, bekliyor ? "Ekleniyor" : "Kadroya katıl"));
  }
  return sayfaKur(ust(`${v.takim.ad} seni kadroya çağırıyor`), [form, kadroBolumu(v, "Henüz kimse katılmadı, ilk sen ol.")]);
}

// ---- Hakem ----

const HAKEM = "/api/hakem";

const hakem = {
  kaynaklar: () => [kaynak(HAKEM)],
  ciz() {
    const v = oku1(HAKEM);
    const m = v.mac;
    baslik(`Hakem ${m.takim1.kisaltma} - ${m.takim2.kisaltma}`);
    const cubuk = orta => [h("span", { class: "hap", style: { height: "44px", "line-height": "44px", "border-radius": "22px", padding: "0 14px", "font-weight": "700" } }, "Hakem"), h("div", { class: "uzat" }, orta), h("span", { style: { width: "72px" } })];
    if (m.durum === "planlandi") {
      const orta = [h("span", { class: "skor", style: { "font-size": "72px" } }, saat(m.tarih) ?? "VS"), h("span", { class: "alt" }, `${macYeri(m)}, ${gun(m.tarih)}`)];
      return sayfaKur(sahne(m, orta, cubuk()), hakemOnce(m));
    }
    const icerik = m.durum === "oynandi" ? [bos("Maç bitti. Sonucu artık yalnızca organizatör değiştirebilir."), olayBolumu({ mac: m, olaylar: v.olaylar })]
      : m.brans === "saha" ? hakemSaha(v) : hakemEspor(v);
    return sayfaKur(sahne(m, sahneSkoru(m), cubuk(m.durum === "canli" ? canliEtiketi() : bittiHapi())), icerik);
  },
};

/** Yanıtı kaybolan istek sunucuda işlenmiş mi: istekten önceki ve sonraki hal karşılaştırılır. */
function hakemIslendi(uc, govde, once, sonra) {
  if (uc === "baslat") return sonra.mac.durum !== "planlandi";
  if (uc === "geri-al") return !sonra.olaylar.some(o => o.id === govde.olayId);
  // Bilgisayardan aynı anda girilen başka bir olay bizimki sanılmasın diye içeriğe de bakılır.
  return sonra.olaylar.some(o => !once.olaylar.some(e => e.id === o.id) && (uc === "gol"
    ? o.takimId === govde.takimId && (o.oyuncu?.id ?? null) === govde.oyuncuId
      && (o.asist?.id ?? null) === govde.asistOyuncuId && o.dakika === govde.dakika
    : o.haritaAdi === govde.haritaAdi && o.skor1 === govde.skor1 && o.skor2 === govde.skor2));
}

/**
 * Hakem isteği. Yanıt kaybolduysa listenin son hali okunmadan düğme açılmaz: olay iki kez yazılmasın ya da
 * geri alınmasın. İstek işlenmişse yanıt gelmiş gibi başarılı sayılır.
 */
async function hakemGonder(uc, govde) {
  const once = oku1(HAKEM);
  const y = await gonder(`${HAKEM}/${uc}`, govde, { hedef: HAKEM });
  if (!y.belirsiz) {
    yerel.hata = y.ok ? null : y.mesaj;
    return y;
  }

  const oneri = { baslat: "maç başlamadıysa", "geri-al": "olay hâlâ listedeyse" }[uc] ?? "kaydın listede yoksa";
  let son = await oku(HAKEM, K);
  while (son.sonuc === "yok") {
    yerel.hata = `Bağlantı yok. Gelince ${oneri} tekrar dene.`;
    ciz();
    await new Promise(bitti => setTimeout(bitti, YOKLAMA));
    son = await oku(HAKEM, K);
  }
  if (son.sonuc === "red") {
    yerel.hata = son.mesaj;
    return y;
  }

  veri.set(kimlik(HAKEM), son.json);
  if (hakemIslendi(uc, govde, once, son.json)) {
    yerel.hata = null;
    return { ok: true, json: son.json };
  }
  yerel.hata = `Bağlantı bir an koptu; ${oneri} tekrar dene.`;
  return y;
}

function hakemOnce(m) {
  const baslat = () => yurut("hakem", async () => {
    const y = await hakemGonder("baslat");
    if (y.ok) depo.yaz(`basladi.${m.id}`, Date.now());
  });
  return [
    h("div", { class: "sut", style: { gap: "10px" } }, hataYazisi(yerel.hata),
      h("button", { type: "button", class: "dgm", disabled: mesgul.has("hakem"), onclick: baslat }, mesgul.has("hakem") ? "Başlatılıyor" : "Maçı başlat")),
    h("p", { class: "ikinci kucuk", style: { "text-align": "center" } }, "Başlatınca maç herkesin telefonunda canlı görünür ve “Kim kazanır?” oylaması kapanır."),
  ];
}

const bitirmeNotu = () => h("p", { class: "ikinci kucuk", style: { "text-align": "center" } }, "Maçı bilgisayardan organizatör bitirir.");

function hakemListesi(ad, satirlar, olaylar) {
  // Hakemin gördüğü son olayın kimliği gider: bu arada yenisi girildiyse sunucu onu silmez.
  const olayId = olaylar[olaylar.length - 1]?.id;
  const geriAl = () => yurut("hakem", async () => { if ((await hakemGonder("geri-al", { olayId })).ok) bildir("Son olay geri alındı."); });
  return bolum(ad, satirlar.length > 0 && h("button", { type: "button", class: "yalin", disabled: mesgul.has("hakem"), onclick: geriAl }, ik("undo-2", "k18"), "Son olayı geri al"),
    satirlar.length > 0 ? h("ul", { class: "liste" }, satirlar) : not("Henüz kayıt yok."));
}

// Anlık skor: art arda dokunuşlar 400 ms bekletilip tek istek olur, istekler üst üste binmez.
const ANLIK_BEKLEME = 400;

const anlikSkor = m => yerel.anlik ?? [m.anlikSkor1 ?? 0, m.anlikSkor2 ?? 0];

function anlikDegistir(m, sira, fark) {
  const skor = [...anlikSkor(m)];
  skor[sira] = Math.max(0, skor[sira] + fark);
  yerel.anlik = skor;
  clearTimeout(yerel.anlikSaati);
  yerel.anlikSaati = setTimeout(anlikGonder, ANLIK_BEKLEME, yerel);
  ciz();
}

async function anlikGonder(ekran) {
  if (ekran !== yerel || ekran.anlikIstek || !ekran.anlik) return;
  const giden = ekran.anlik;
  ekran.anlikIstek = gonder(`${HAKEM}/anlik`, { skor1: giden[0], skor2: giden[1], olaySayisi: ekran.girisOlay }, { hedef: HAKEM });
  const y = await ekran.anlikIstek;
  ekran.anlikIstek = null;
  if (ekran !== yerel || mesgul.has("hakem")) return;
  const tekrarla = y.belirsiz || y.durum === 429 || y.durum === 503;
  if (ekran.anlik !== giden || tekrarla) {
    // Bu sırada yeni dokunuş geldi ya da istek ulaşmadı: son skor yeniden gönderilir.
    clearTimeout(ekran.anlikSaati);
    ekran.anlikSaati = setTimeout(anlikGonder, tekrarla ? 1500 : ANLIK_BEKLEME, ekran);
    return;
  }
  ekran.anlik = null;
  ekran.hata = y.ok ? null : y.mesaj;
  ciz();
}

function hakemEspor(v) {
  const m = v.mac, bekliyor = mesgul.has("hakem"), olaySayisi = v.olaylar.length;
  // Yazılan ad ve skor tek bir haritaya aittir: harita bilgisayardan bitirildiyse sonrakine taşınmaz.
  if (!bekliyor && yerel.girisOlay !== olaySayisi) {
    if (yerel.girisOlay !== undefined) { clearTimeout(yerel.anlikSaati); yerel.anlik = null; yerel.harita = ""; }
    yerel.girisOlay = olaySayisi;
  }
  const no = haritaNo(m), skor = anlikSkor(m);
  yerel.harita ??= "";
  const bitir = olay => {
    olay.preventDefault();
    yurut("hakem", async () => {
      clearTimeout(yerel.anlikSaati);
      await yerel.anlikIstek; // Yoldaki anlık skor, yeni haritanın skoru sanılmasın.
      const y = await hakemGonder("harita", { haritaAdi: yerel.harita.trim() || `${no}. harita`, skor1: skor[0], skor2: skor[1], olaySayisi });
      if (y.ok) { yerel.anlik = null; yerel.harita = ""; bildir("Harita kaydedildi."); }
    });
  };
  const satir = (takim, i) => h("div", { class: "tek" }, egik(takim, 36), h("span", { class: "uzat" }),
    h("button", { type: "button", class: "arti", "aria-label": `${takim.ad} bir azalt`, disabled: bekliyor || skor[i] === 0, onclick: () => anlikDegistir(m, i, -1) }, ik("minus")),
    h("span", { class: "skor", style: { "font-size": "44px", width: "60px", "text-align": "center" } }, skor[i]),
    h("button", { type: "button", class: "arti", "aria-label": `${takim.ad} bir artır`, disabled: bekliyor, onclick: () => anlikDegistir(m, i, 1) }, ik("plus")));
  const giris = v.seriBitti
    ? [bos("Seri bitti, yeni harita girilmez. Yanlışlık varsa son haritayı geri al."), hataYazisi(yerel.hata)]
    : [
      bolum(`${no}. harita`, sagNot("anlık skor, isteğe bağlı"), satir(m.takim1, 0), satir(m.takim2, 1),
        not("Skor her dokunuşta takip sayfasında görünür. İstersen boş bırak, yalnızca harita sonunu gir.")),
      h("form", { class: "sut", style: { gap: "22px" }, onsubmit: bitir, novalidate: true },
        h("div", null, h("label", { class: "etiket", for: "hr" }, "Harita adı"),
          h("input", { class: "alan", id: "hr", maxlength: 40, autocomplete: "off", placeholder: `${no}. harita`, deger: yerel.harita, oninput: o => { yerel.harita = o.target.value; ciz(); } }), hataYazisi(yerel.hata)),
        h("button", { type: "submit", class: "dgm", disabled: bekliyor }, ik("check", "k20"), "Haritayı bitir")),
    ];
  return [...giris, hakemListesi("Haritalar", haritaListesi(m, v.olaylar, { yeniUstte: true }), v.olaylar), bitirmeNotu()];
}

function hakemSaha(v) {
  const m = v.mac, bekliyor = mesgul.has("hakem");
  const gol = (yerel.gol ??= {});
  const takim = [m.takim1, m.takim2].find(t => t.id === gol.takimId);
  const kadro = takim === m.takim1 ? v.kadro1 : v.kadro2;
  // Maçı bu telefon başlattıysa dakika kendiliğinden ilerler; yoksa son golün dakikasından başlar.
  const basladi = depo.al(`basladi.${m.id}`);
  const gecen = basladi ? Math.min(200, Math.floor((Date.now() - basladi) / 60000) + 1) : null;
  const dakika = gol.dakika ?? String(gecen ?? m.sonDakika ?? "");
  const dakikaDegistir = fark => { gol.dakika = String(Math.min(200, Math.max(0, (Number(dakika) || 0) + fark))); ciz(); };
  const kaydet = () => yurut("hakem", async () => {
    const y = await hakemGonder("gol", { takimId: gol.takimId, oyuncuId: gol.oyuncuId ?? null, asistOyuncuId: gol.asistId ?? null, dakika: dakika === "" ? null : Number(dakika) });
    if (y.ok) { yerel.gol = {}; bildir(`Gol, ${takim.ad}!`); }
  });
  const takimDugmesi = t => h("button", { type: "button", class: "takim-gol tk", renk: t.rozetRengi, "aria-pressed": String(t === takim), "aria-label": `${t.ad} gol`, disabled: bekliyor,
    onclick: () => { yerel.gol = t === takim ? {} : { takimId: t.id, dakika: gol.dakika }; ciz(); } }, ik("plus"), "Gol");
  const oyuncu = (metin, secili, onclick) => h("button", { type: "button", class: "secim", "aria-pressed": String(secili), disabled: bekliyor, onclick }, h("span", { class: "tek-satir" }, metin));
  return [
    h("div", { class: "sat", style: { gap: "14px" } }, takimDugmesi(m.takim1), takimDugmesi(m.takim2)),
    takim ? [
      h("div", null, h("span", { class: "etiket" }, `${takim.ad}, golü atan`), h("div", { class: "secimler" },
        kadro.map(o => oyuncu(o.nick, gol.oyuncuId === o.id, () => { gol.oyuncuId = gol.oyuncuId === o.id ? null : o.id; if (gol.asistId === o.id) gol.asistId = null; ciz(); })),
        oyuncu("Belli değil", !gol.oyuncuId, () => { gol.oyuncuId = null; ciz(); }))),
      h("div", null, h("span", { class: "etiket" }, "Asist"), h("div", { class: "secimler" }, oyuncu("Yok", !gol.asistId, () => { gol.asistId = null; ciz(); }),
        kadro.filter(o => o.id !== gol.oyuncuId).map(o => oyuncu(o.nick, gol.asistId === o.id, () => { gol.asistId = o.id; ciz(); })))),
      h("div", { class: "sat", style: { "justify-content": "space-between" } }, h("label", { class: "etiket", for: "dk", style: { margin: "0" } }, "Dakika"),
        h("div", { class: "sat", style: { gap: "6px" } },
          h("button", { type: "button", class: "arti", "aria-label": "Bir dakika azalt", disabled: bekliyor, onclick: () => dakikaDegistir(-1) }, ik("minus")),
          h("input", { class: "skor dakika", id: "dk", inputmode: "numeric", maxlength: 3, autocomplete: "off", placeholder: "–", deger: dakika, oninput: o => { gol.dakika = o.target.value.replace(/\D/g, ""); ciz(); } }),
          h("button", { type: "button", class: "arti", "aria-label": "Bir dakika artır", disabled: bekliyor, onclick: () => dakikaDegistir(1) }, ik("plus")))),
      h("div", null, hataYazisi(yerel.hata), h("button", { type: "button", class: "dgm", disabled: bekliyor, onclick: kaydet }, bekliyor ? "Kaydediliyor" : "Golü kaydet")),
    ] : h("div", null, h("p", { class: "ikinci kucuk", style: { "text-align": "center" } }, `Golü atan takıma dokun: solda ${m.takim1.ad}, sağda ${m.takim2.ad}.`), hataYazisi(yerel.hata)),
    hakemListesi("Goller", golListesi(m, v.olaylar), v.olaylar), bitirmeNotu(),
  ];
}

// Hakemin dakikası ve "bugün / yarın" yazıları veri gelmese de ilerlesin.
setInterval(() => { if (!document.hidden && cizilenRota) ciz(); }, 20000);

let boyutSaati;
window.addEventListener("resize", () => { clearTimeout(boyutSaati); boyutSaati = setTimeout(ciz, 150); });

// ---- Başlangıç ----

const ekranlar = { ana, turnuvalar, turnuva, mac, takimim: takimSayfasi, kayit, takim: takimDaveti, hakem };
rota = rotaCoz();
ciz();
yokla();
