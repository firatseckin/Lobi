// Takım renginden CSS değişkenleri. Kullanım: takimRengiUygula(eleman, "#8BC34A")
// Yazı koyuysa geçiş yalnızca beyaza açılır, beyazsa yalnızca koyulaşır; kontrast düşmez.
(function () {
  const KOYU = [22, 19, 29], BEYAZ = [255, 255, 255], GECE = [10, 6, 20];
  const coz = h => [1, 3, 5].map(i => parseInt(h.slice(i, i + 2), 16));
  const yaz = r => "#" + r.map(v => Math.round(v).toString(16).padStart(2, "0")).join("");
  const isik = r => {
    const [a, b, c] = r.map(v => { v /= 255; return v <= 0.03928 ? v / 12.92 : Math.pow((v + 0.055) / 1.055, 2.4); });
    return 0.2126 * a + 0.7152 * b + 0.0722 * c;
  };
  const kontrast = (a, b) => { const x = isik(a), y = isik(b); return (Math.max(x, y) + 0.05) / (Math.min(x, y) + 0.05); };
  const karistir = (ust, r, oran) => r.map((v, i) => ust[i] * oran + v * (1 - oran));

  window.takimRengi = function (hex) {
    if (!/^#[0-9a-f]{6}$/i.test(hex || "")) hex = "#6C47F0";
    const r = coz(hex), beyazMi = kontrast(r, BEYAZ) >= kontrast(r, KOYU);
    return beyazMi
      ? { a: yaz(r), b: yaz(karistir(GECE, r, 0.34)), y: "#ffffff" }
      : { a: yaz(karistir(BEYAZ, r, 0.28)), b: yaz(r), y: "#16131d" };
  };
  window.takimRengiUygula = function (el, hex) {
    const t = window.takimRengi(hex);
    el.style.setProperty("--a", t.a); el.style.setProperty("--b", t.b); el.style.setProperty("--y", t.y);
  };
})();
