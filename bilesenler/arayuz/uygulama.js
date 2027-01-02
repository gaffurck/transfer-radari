'use strict';

const kopru = window.chrome && window.chrome.webview;
const gonder = (tip, ek) => { if (kopru) kopru.postMessage({ tip, ...ek }); };
const $ = (secici) => document.querySelector(secici);

// Anahtarlar Yazi.cs'teki Siniflandirici.Kulupler ile aynı. Kulüp adları özel isim, çevrilmez.
const KULUPLER = {
  bjk: 'Beşiktaş', fb: 'Fenerbahçe', gs: 'Galatasaray', ts: 'Trabzonspor',
  // Anadolu kulüpleri
  alanyaspor: 'Alanyaspor', basaksehir: 'Başakşehir', corum: 'Çorum FK', amed: 'Diyarbakır Temsilcisi',
  erzurumspor: 'Erzurumspor', eyupspor: 'Eyüpspor', gaziantep: 'Gaziantep FK', genclerbirligi: 'Gençlerbirliği',
  goztepe: 'Göztepe', kasimpasa: 'Kasımpaşa', kocaelispor: 'Kocaelispor', konyaspor: 'Konyaspor',
  rizespor: 'Rizespor', samsunspor: 'Samsunspor',
};
const SAYFA = 80;

const d = {
  hazir: false,
  haberler: new Map(),
  muhabirler: [],
  ayar: {},
  x: {},
  site: {},                // haber siteleri
  esik: 0,                // bundan sonra düşenler "yeni"
  adet: SAYFA,
  bekleyen: new Set(),     // kullanıcı aşağıdayken düşen, henüz çizilmeyenler
  acikGruplar: new Set(),
  suz: { kaynak: 'x', muhabir: null, kulup: null, ara: '', transfer: true },
};

/* ---------- Küçük yardımcılar ---------- */

function el(etiket, ozellik, ...cocuklar) {
  const n = document.createElement(etiket);
  for (const [ad, v] of Object.entries(ozellik || {})) {
    if (v === undefined || v === null || v === false) continue;
    if (ad === 'sinif') n.className = v;
    else if (ad.startsWith('on')) n.addEventListener(ad.slice(2), v);
    else n.setAttribute(ad, v === true ? '' : v);
  }
  n.append(...cocuklar.flat().filter((c) => c !== undefined && c !== null && c !== false));
  return n;
}

function simge(ad) {
  const svg = document.createElementNS('http://www.w3.org/2000/svg', 'svg');
  const use = document.createElementNS('http://www.w3.org/2000/svg', 'use');
  use.setAttribute('href', '#s-' + ad);
  svg.append(use);
  svg.setAttribute('aria-hidden', 'true');
  return svg;
}

function bag(icerik, adres, sinif) {
  return el('a', { href: adres, sinif, onclick: (e) => { e.preventDefault(); gonder('ac', { adres }); } }, icerik);
}

const saatYaz = new Intl.DateTimeFormat('tr-TR', { hour: '2-digit', minute: '2-digit' });
const gunYaz = new Intl.DateTimeFormat('tr-TR', { day: 'numeric', month: 'long', weekday: 'long' });
const tamYaz = new Intl.DateTimeFormat('tr-TR', { dateStyle: 'long', timeStyle: 'short' });

function gecenSure(ms) {
  const dk = Math.floor((Date.now() - ms) / 60000);
  if (dk < 1) return 'şimdi';
  if (dk < 60) return dk + ' dk önce';
  const sa = Math.floor(dk / 60);
  return sa < 24 ? sa + ' sa önce' : Math.floor(sa / 24) + ' gün önce';
}

function gunAdi(ms) {
  const gun = new Date(ms).toDateString();
  if (gun === new Date().toDateString()) return 'Bugün';
  if (gun === new Date(Date.now() - 864e5).toDateString()) return 'Dün';
  return gunYaz.format(ms);
}

const sade = (s) => (s || '').toLocaleLowerCase('tr').normalize('NFD').replace(/[\u0300-\u036f]/g, '').replace(/ı/g, 'i');
const muhabirBul = (k) => d.muhabirler.find((m) => m.kullanici.toLowerCase() === k) || { ad: '@' + k, kullanici: k };

let bilgiSaati;
function bilgiVer(metin) {
  const b = $('#bilgi');
  const yer = $('#ayarlar').open ? $('#ayarlar') : document.body;
  if (b.parentNode !== yer) yer.append(b);      // Ayarlar açıkken onun altında kalıp görünmez olmasın
  b.textContent = metin;
  b.classList.add('acik');
  clearTimeout(bilgiSaati);
  bilgiSaati = setTimeout(() => b.classList.remove('acik'), Math.max(4500, metin.length * 60));
}

/* ---------- Satırlar: tweetler tek tek, haber siteleri olay olay ---------- */

function satirlar() {
  const cikti = [];
  const gruplar = new Map();
  for (const h of d.haberler.values()) {
    if (d.bekleyen.has(h.kimlik)) continue;
    if (h.tur === 'x') {
      cikti.push({ anahtar: h.kimlik, bas: h, diger: [], muhabirler: h.muhabirler });
    } else if (gruplar.has(h.grup)) {
      gruplar.get(h.grup).push(h);
    } else {
      gruplar.set(h.grup, [h]);
    }
  }
  for (const [grup, liste] of gruplar) {
    liste.sort((a, b) => a.zaman - b.zaman);
    cikti.push({ anahtar: 'grup:' + grup, bas: liste[0], diger: liste.slice(1), muhabirler: [...new Set(liste.flatMap((h) => h.muhabirler))] });
  }
  return cikti.sort((a, b) => b.bas.zaman - a.bas.zaman);
}

const hepsi = (r) => [r.bas, ...r.diger];

function uyar(r, transferDisiDahil) {
  const s = d.suz;
  if (r.bas.tur !== s.kaynak) return false;
  if (s.muhabir && !r.muhabirler.includes(s.muhabir)) return false;
  if (s.kulup && !hepsi(r).some((h) => h.kulupler.includes(s.kulup))) return false;
  if (s.ara) {
    const metin = sade(hepsi(r).map((h) => h.metin + ' ' + (h.alinti ? h.alinti.metin : '') + ' ' + (h.kaynak || '')).join(' ') + ' ' + r.muhabirler.map((k) => muhabirBul(k).ad).join(' '));
    if (!sade(s.ara).split(/\s+/).every((p) => metin.includes(p))) return false;
  }
  return transferDisiDahil || !s.transfer || hepsi(r).some((h) => h.transfer);
}

const yeniMi = (r) => r.bas.gelis > d.esik;

/* ---------- Parçalar ---------- */

function yuz(m, siteden) {
  const harfler = m.ad.replace('@', '').split(/\s+/).map((p) => p[0]).filter(Boolean);
  const harf = () => el('span', { sinif: 'harf' }, (harfler[0] + (harfler.length > 1 ? harfler[harfler.length - 1] : '')).toLocaleUpperCase('tr'));
  const ic = m.resim ? el('img', { src: m.resim, alt: '', onerror: () => ic.replaceWith(harf()) }) : harf();
  return el('span', { sinif: 'yuz' }, ic,
    siteden && el('span', { sinif: 'rozet', title: 'Haber sitesi' }, simge('gazete')));
}

function metniIsle(metin, baglar) {
  const kacir = (s) => s.replace(/[.*+?^${}()|[\]\\]/g, '\\$&');
  const kalip = new RegExp('(' + [...baglar.map((b) => kacir(b.gorunen)), '(?<![\\p{L}0-9_])[@#][\\p{L}0-9_]+'].join('|') + ')', 'gu');
  return metin.split(kalip).filter(Boolean).map((p) => {
    const b = baglar.find((x) => x.gorunen === p);
    if (b) return bag(p, b.adres);
    if (/^@[A-Za-z0-9_]{1,15}$/.test(p)) return bag(p, 'https://x.com/' + p.slice(1));
    if (/^#[\p{L}0-9_]+$/u.test(p)) return bag(p, 'https://x.com/hashtag/' + encodeURIComponent(p.slice(1)));
    return p;
  });
}

function medya(gorseller, adres) {
  const liste = gorseller.filter((g) => g.adres && g.adres.startsWith('https://pbs.twimg.com/')).slice(0, 4);
  if (!liste.length) return null;
  return el('div', { sinif: 'medya medya-' + liste.length }, liste.map((g) => {
    const img = el('img', { src: g.adres + '?name=small', alt: g.tur === 'video' ? 'Video görüntüsü' : 'Tweetteki fotoğraf', loading: 'lazy' });
    const dugme = el('button', { type: 'button', title: "X'te aç", onclick: () => gonder('ac', { adres }) }, img,
      g.tur === 'video' && el('span', { sinif: 'oynat' }, simge('oynat')));
    if (liste.length === 1 && g.en && g.boy) dugme.style.aspectRatio = String(Math.max(0.9, g.en / g.boy));
    return dugme;
  }));
}

const kulupEtiketleri = (h) => h.kulupler.map((k) => el('span', { sinif: 'etiket' }, el('i', { sinif: 'forma forma-' + k }), KULUPLER[k]));

function zamanKutusu(h) {
  return el('div', { sinif: 'zaman' },
    el('time', { sinif: 'saat', title: tamYaz.format(h.zaman), datetime: new Date(h.zaman).toISOString() }, saatYaz.format(h.zaman)),
    Date.now() - h.zaman < 864e5 && el('span', { sinif: 'gecen', 'data-zaman': h.zaman }, gecenSure(h.zaman)));
}

function tweetCiz(r) {
  const h = r.bas;
  const m = muhabirBul(h.muhabirler[0]);
  return el('article', { sinif: 'kayit' }, zamanKutusu(h), yuz(m),
    el('div', { sinif: 'govde' },
      el('div', { sinif: 'kimden' }, el('span', { sinif: 'isim' }, m.ad), el('span', {}, '@' + m.kullanici), h.ozel && el('span', { sinif: 'ozel' }, 'Özel haber')),
      h.rtAd && el('div', { sinif: 'kimden' }, 'Yeniden paylaştı: ' + h.rtAd),
      h.metin && el('p', { sinif: 'metin' }, metniIsle(h.metin, h.baglar)),
      medya(h.gorseller, h.baglanti),
      h.alinti && el('div', { sinif: 'alinti' },
        el('div', { sinif: 'kimden' }, el('span', { sinif: 'isim' }, h.alinti.ad), el('span', {}, '@' + h.alinti.kullanici)),
        h.alinti.metin && el('p', { sinif: 'metin' }, metniIsle(h.alinti.metin, [])),
        medya(h.alinti.gorseller, h.alinti.baglanti)),
      el('div', { sinif: 'alt' }, bag("X'te aç", h.baglanti), kulupEtiketleri(h))));
}

function haberCiz(r) {
  const h = r.bas;
  const kisiler = r.muhabirler.map(muhabirBul);
  const digerleri = [...r.diger].reverse();
  return el('article', { sinif: 'kayit' }, zamanKutusu(h), yuz(kisiler[0], true),
    el('div', { sinif: 'govde' },
      el('div', { sinif: 'kimden' }, el('span', { sinif: 'isim' }, h.kaynak || 'Haber sitesi'), el('span', {}, kisiler.map((m) => m.ad).join(', ') + ' adı geçiyor')),
      el('h3', { sinif: 'haber-basligi' }, bag(h.metin, h.baglanti)),
      digerleri.length > 0 && el('details', {
        sinif: 'diger',
        open: d.acikGruplar.has(r.anahtar),
        ontoggle: (e) => d.acikGruplar[e.target.open ? 'add' : 'delete'](r.anahtar),
      },
      el('summary', {}, 'Aynı konuda ' + digerleri.length + ' haber daha'),
      el('ul', {}, digerleri.map((x) => el('li', {}, el('time', { title: tamYaz.format(x.zaman) }, saatYaz.format(x.zaman)),
        el('div', {}, bag(x.metin, x.baglanti), el('span', {}, x.kaynak)))))),
      el('div', { sinif: 'alt' }, bag('Haberi aç', h.baglanti), kulupEtiketleri(h))));
}

/* ---------- Çizim ---------- */

const onbellek = new Map();     // değişmeyen kaydın düğümü yeniden kurulmaz; resimler titremez

function kayitDugumu(r, dustu) {
  const imza = r.bas.kimlik + '|' + r.bas.baglanti + '|' + r.diger.length + '|' + r.muhabirler.map((k) => muhabirBul(k).resim || '').join();
  let k = onbellek.get(r.anahtar);
  if (!k || k.imza !== imza) {
    k = { imza, dugum: r.bas.tur === 'x' ? tweetCiz(r) : haberCiz(r) };
    k.dugum.dataset.anahtar = r.anahtar;
    onbellek.set(r.anahtar, k);
  }
  k.dugum.classList.toggle('yeni', yeniMi(r));
  if (dustu && dustu.has(r.bas.kimlik)) {
    k.dugum.classList.add('simdi-dustu');
    k.dugum.addEventListener('animationend', () => k.dugum.classList.remove('simdi-dustu'), { once: true });
  }
  return k.dugum;
}

function akisCiz(dustu) {
  const tumu = satirlar();
  const gorunen = tumu.filter((r) => uyar(r));
  const gizli = d.suz.transfer ? tumu.filter((r) => uyar(r, true)).length - gorunen.length : 0;
  const cocuklar = [];
  let gun = null;
  for (const r of gorunen.slice(0, d.adet)) {
    const ad = gunAdi(r.bas.zaman);
    if (ad !== gun) cocuklar.push(el('h2', { sinif: 'gun' }, ad));
    gun = ad;
    cocuklar.push(kayitDugumu(r, dustu));
  }
  if (!gorunen.length) cocuklar.push(bosluk(gizli));
  if (gorunen.length > d.adet) {
    cocuklar.push(el('div', { sinif: 'not' }, el('button', { type: 'button', sinif: 'dugme', onclick: () => { d.adet += SAYFA; akisCiz(); } }, 'Daha eskileri göster')));
  } else if (gizli && gorunen.length) {
    cocuklar.push(el('div', { sinif: 'not' }, 'Transferle ilgisi olmayan ' + gizli + ' gönderi gizlendi. ', transferDisiDugmesi()));
  }
  $('#akis').replaceChildren(...cocuklar);
}

const transferDisiDugmesi = () => el('button', { type: 'button', sinif: 'duz-dugme', onclick: () => { d.suz.transfer = false; suzgecDegisti(); } }, 'Onları da göster');

function bosluk(gizli) {
  const s = d.suz;
  const kaynak = s.kaynak === 'x' ? d.x : d.site;
  const kaynakBos = ![...d.haberler.values()].some((h) => h.tur === s.kaynak);
  if (!d.hazir || (kaynakBos && (kaynak.mesgul || kaynak.durum === 'baglaniyor'))) {
    return el('div', { sinif: 'bos' }, el('p', {}, s.kaynak === 'x' ? 'İlk tweetler getiriliyor…' : 'Haber siteleri taranıyor…'));
  }
  if (kaynak.durum === 'kapali') return el('div', { sinif: 'bos' }, el('p', {}, "Haber siteleri taranmıyor. Ayarlar'dan açabilirsin."));
  if (kaynakBos && kaynak.durum === 'hata') return el('div', { sinif: 'bos' }, el('p', {}, kaynak.mesaj + '.'));
  if (gizli) return el('div', { sinif: 'bos' }, el('p', {}, 'Burada transfer haberi yok, transfer dışı ' + gizli + ' gönderi var.'), transferDisiDugmesi());
  if (s.muhabir || s.kulup || s.ara) {
    return el('div', { sinif: 'bos' }, el('p', {}, 'Bu seçime uyan haber yok.'),
      el('button', { type: 'button', sinif: 'dugme', onclick: () => { Object.assign(s, { muhabir: null, kulup: null, ara: '' }); $('#ara').value = ''; suzgecDegisti(); } }, 'Seçimleri kaldır'));
  }
  return el('div', { sinif: 'bos' }, el('p', {}, 'Henüz haber yok. Yeni bir haber düşünce burada göreceksin.'));
}

function muhabirleriCiz() {
  const tumu = satirlar().filter((r) => r.bas.tur === d.suz.kaynak && (!d.suz.transfer || hepsi(r).some((h) => h.transfer)));
  const satir = (anahtar, isim, resim, benim) => {
    const yeni = benim.filter(yeniMi).length;
    const bos = d.suz.kaynak === 'x' && (d.x.okunamayan || []).includes(anahtar) ? 'X hesabı okunamadı' : 'Son 7 günde haber yok';
    const son = el('span', { sinif: 'son' }, benim.length ? el('span', { 'data-zaman': benim[0].bas.zaman }, gecenSure(benim[0].bas.zaman)) : bos);
    return el('button', {
      type: 'button', sinif: 'muhabir', 'aria-pressed': String(d.suz.muhabir === anahtar),
      onclick: () => { d.suz.muhabir = d.suz.muhabir === anahtar ? null : anahtar; suzgecDegisti(); },
    }, resim, el('span', { sinif: 'isim' }, isim, son), yeni > 0 && el('span', { sinif: 'sayac', title: yeni + ' yeni haber' }, String(yeni)));
  };
  $('#muhabirler').replaceChildren(
    satir(null, 'Bütün muhabirler', el('span', { sinif: 'hepsi-simge' }, simge('saha')), tumu),
    ...d.muhabirler.map((m) => {
      const k = m.kullanici.toLowerCase();
      return satir(k, m.ad, yuz(m), tumu.filter((r) => r.muhabirler.includes(k)));
    }));
  const yeniler = tumu.filter(yeniMi).length;
  document.title = (yeniler ? '(' + yeniler + ') ' : '') + 'Transfer Radarı';
}

function kaynaklariCiz() {
  const x = $('#durum-x');
  const s = $('#durum-site');
  const bakildi = (k) => (k.mesgul ? 'şimdi bakılıyor' : k.son ? [el('span', { 'data-zaman': k.son }, gecenSure(k.son)), ' bakıldı'] : 'bağlanıyor');
  x.dataset.durum = d.x.durum || '';
  x.dataset.mesgul = String(!!d.x.mesgul);
  x.replaceChildren(el('div', {}, d.x.durum === 'giris' ? 'X giriş istiyor' : 'Tweetler', el('br'),
    d.x.durum === 'giris'
      ? el('button', { type: 'button', sinif: 'saha-giris', onclick: () => gonder('xGiris') }, 'Giriş yap')
      : el('span', {}, d.x.durum === 'hata' ? d.x.mesaj : bakildi(d.x))));
  s.dataset.durum = d.site.durum || '';
  s.dataset.mesgul = String(!!d.site.mesgul);
  s.replaceChildren(el('div', {}, 'Haber siteleri', el('br'),
    el('span', {}, d.site.durum === 'kapali' ? 'kapalı' : d.site.durum === 'hata' ? d.site.mesaj : bakildi(d.site))));
  $('#x-cagri').hidden = !d.hazir || d.x.durum !== 'giris';
  $('#ayar-x-durum').textContent = d.x.durum === 'giris' ? 'X giriş istiyor' : d.x.girisli ? 'Tweetler X hesabınla okunuyor' : 'Tweetler herkese açık profillerden okunuyor, giriş gerekmiyor';
  $('#ayar-x-dugme').textContent = d.x.durum === 'giris' ? 'Giriş yap' : 'Bu bilgisayardaki oturumu sil';
  $('#ayar-x-dugme').hidden = d.x.durum !== 'giris' && !d.x.girisli;
}

function suzgecleriCiz() {
  document.querySelectorAll('[data-kaynak]').forEach((b) => b.setAttribute('aria-pressed', String(b.dataset.kaynak === d.suz.kaynak)));
  $('#kulupler').replaceChildren(...Object.entries(KULUPLER).map(([k, ad]) => el('button', {
    type: 'button', sinif: 'kulup', 'aria-pressed': String(d.suz.kulup === k),
    onclick: () => { d.suz.kulup = d.suz.kulup === k ? null : k; suzgecDegisti(); },
  }, el('i', { sinif: 'forma forma-' + k }), ad)));
  $('#yalniz-transfer').checked = d.suz.transfer;
}

function ayarlariCiz() {
  document.querySelectorAll('[data-ayar]').forEach((g) => { g.checked = !!d.ayar[g.dataset.ayar]; });
  document.querySelectorAll('[data-tema]').forEach((b) => b.setAttribute('aria-pressed', String(b.dataset.tema === (d.ayar.tema || ''))));
  $('#x-araligi').value = String(d.ayar.xAraligi || 2);
  $('#kurulum').hidden = !d.hazir || d.ayar.kurulumGoruldu || (d.kisayolVar && d.ayar.baslangictaAc);
  $('#kurulum-kisayol').hidden = d.kisayolVar;
  $('#kurulum-baslat').hidden = d.ayar.baslangictaAc;
  $('#ayar-muhabirler').replaceChildren(...d.muhabirler.map((m) => el('li', {}, yuz(m), el('div', {}, m.ad, el('small', {}, '@' + m.kullanici)),
    d.muhabirler.length > 1 && el('button', { type: 'button', sinif: 'dugme', 'aria-label': m.ad + ' listeden çıkar', onclick: () => gonder('muhabirSil', { kullanici: m.kullanici }) }, 'Çıkar'))));
}

function suzgecDegisti() {
  d.adet = SAYFA;
  bekleyenleriAl();
  suzgecleriCiz();
  muhabirleriCiz();
  akisCiz();
  $('#kaydir').scrollTop = 0;
}

function hepsiniCiz() {
  onbellek.clear();
  suzgecleriCiz();
  muhabirleriCiz();
  kaynaklariCiz();
  ayarlariCiz();
  akisCiz();
}

/* ---------- Yeni düşenler ---------- */

function bekleyenleriAl() {
  d.bekleyen.clear();
  $('#yeni-var').hidden = true;
}

function yenileriEkle(liste) {
  liste.forEach((h) => d.haberler.set(h.kimlik, h));
  // Kullanıcı aşağıda okuyorsa satırlar ayağının altından kaymasın; yukarıda bir düğme çıkar.
  if ($('#kaydir').scrollTop > 160) {
    liste.forEach((h) => d.bekleyen.add(h.kimlik));
    const taslak = satirlariBekleyenle();
    $('#yeni-var').textContent = taslak + ' yeni haber';
    $('#yeni-var').hidden = taslak === 0;
  } else {
    akisCiz(new Set(liste.map((h) => h.kimlik)));
  }
  muhabirleriCiz();
}

function satirlariBekleyenle() {
  const bekleyen = d.bekleyen;
  d.bekleyen = new Set();
  const sayi = satirlar().filter((r) => bekleyen.has(r.bas.kimlik) && uyar(r)).length;
  d.bekleyen = bekleyen;
  return sayi;
}

function haberiGoster(kimlik) {
  const h = d.haberler.get(kimlik);
  if (!h) return;
  const anahtar = h.tur === 'x' ? h.kimlik : 'grup:' + h.grup;
  bekleyenleriAl();
  const r = satirlar().find((s) => s.anahtar === anahtar);
  if (!uyar(r)) {
    Object.assign(d.suz, { kaynak: h.tur, muhabir: null, kulup: null, ara: '', transfer: d.suz.transfer && hepsi(r).some((x) => x.transfer) });
    $('#ara').value = '';
    suzgecleriCiz();
    muhabirleriCiz();
  }
  d.adet = Math.max(d.adet, satirlar().filter((s) => uyar(s)).findIndex((s) => s.anahtar === anahtar) + 1);
  akisCiz();
  const dugum = onbellek.get(anahtar).dugum;
  dugum.scrollIntoView({ block: dugum.offsetHeight > $('#kaydir').clientHeight * 0.7 ? 'start' : 'center' });    // uzun haberin başı görünsün
  dugum.classList.add('vurgula');
  dugum.addEventListener('animationend', () => dugum.classList.remove('vurgula'), { once: true });
}

/* ---------- Programdan gelenler ---------- */

function al(m) {
  switch (m.tip) {
    case 'durum':
      Object.assign(d, { hazir: true, haberler: new Map(m.haberler.map((h) => [h.kimlik, h])), muhabirler: m.muhabirler, ayar: m.ayar, kisayolVar: m.kisayolVar, x: m.x, site: m.site });
      if (!d.esik) d.esik = m.sonGorulme || Date.now();      // ilk açılışta her şey "yeni" sayılmasın
      if (d.suz.muhabir && !m.muhabirler.some((k) => k.kullanici.toLowerCase() === d.suz.muhabir)) d.suz.muhabir = null;
      bekleyenleriAl();
      hepsiniCiz();
      break;
    case 'yeni':
      yenileriEkle(m.haberler);
      break;
    case 'duzeltilen':
      m.haberler.forEach((h) => d.haberler.set(h.kimlik, h));
      akisCiz();
      break;
    case 'kaynak':
      d.x = m.x;
      d.site = m.site;
      kaynaklariCiz();
      muhabirleriCiz();
      if (!document.querySelector('.kayit')) akisCiz();      // boş ekrandaki açıklama güncellensin
      break;
    case 'muhabirler':
      d.muhabirler = m.muhabirler;
      muhabirleriCiz();
      ayarlariCiz();
      akisCiz();
      break;
    case 'ayar':
      d.ayar = m.ayar;
      d.kisayolVar = m.kisayolVar;
      ayarlariCiz();
      break;
    case 'odak':
      // Pencereden çıkınca görülenler eskir; geri dönünce yalnız arada düşenler "yeni" görünür.
      if (m.etkin) {
        if (d.sonrakiEsik) d.esik = d.sonrakiEsik;
        d.sonrakiEsik = 0;
        muhabirleriCiz();
        akisCiz();
      } else {
        d.sonrakiEsik = m.sonGorulme;
      }
      break;
    case 'goster':
      haberiGoster(m.kimlik);
      break;
    case 'bilgi':
      bilgiVer(m.metin);
      break;
  }
}

/* ---------- Olaylar ---------- */

document.querySelectorAll('[data-kaynak]').forEach((b) => b.addEventListener('click', () => { d.suz.kaynak = b.dataset.kaynak; suzgecDegisti(); }));
$('#yalniz-transfer').addEventListener('change', (e) => { d.suz.transfer = e.target.checked; suzgecDegisti(); });
$('#ara').addEventListener('input', (e) => { d.suz.ara = e.target.value.trim(); d.adet = SAYFA; bekleyenleriAl(); akisCiz(); });
$('#kulupler').addEventListener('wheel', (e) => { if (e.deltaY) { e.preventDefault(); e.currentTarget.scrollLeft += e.deltaY; } }, { passive: false });      // fare tekerleği şeridi yana kaydırsın
$('#yeni-var').addEventListener('click', () => { bekleyenleriAl(); akisCiz(); $('#kaydir').scrollTo({ top: 0, behavior: 'smooth' }); });
$('#yenile').addEventListener('click', () => gonder('yenile'));
document.querySelectorAll('[data-x-giris]').forEach((b) => b.addEventListener('click', () => gonder('xGiris')));

$('#ayar-ac').addEventListener('click', () => { ayarlariCiz(); kaynaklariCiz(); $('#ayarlar').showModal(); });
$('#ayar-kapat').addEventListener('click', () => $('#ayarlar').close());
$('#ayarlar').addEventListener('click', (e) => { if (e.target === e.currentTarget) e.currentTarget.close(); });
$('#ayarlar').addEventListener('close', () => document.body.append($('#bilgi')));
document.querySelectorAll('[data-ayar]').forEach((g) => g.addEventListener('change', () => gonder('ayar', { ad: g.dataset.ayar, deger: g.checked })));
document.querySelectorAll('[data-tema]').forEach((b) => b.addEventListener('click', () => gonder('ayar', { ad: 'tema', deger: b.dataset.tema })));
$('#x-araligi').addEventListener('change', (e) => gonder('ayar', { ad: 'xAraligi', deger: Number(e.target.value) }));
$('#bildirim-dene').addEventListener('click', () => {
  bilgiVer('Bildirim gönderildi. Ekranda görmediysen bildirim merkezine bak: tam ekran bir program ya da "Rahatsız etme" açıkken Windows onu oraya koyar.');
  gonder('bildirimDene');
});
$('#kisayol').addEventListener('click', () => gonder('kisayol'));
$('#kurulum-kisayol').addEventListener('click', () => gonder('kisayol'));
$('#kurulum-baslat').addEventListener('click', () => gonder('ayar', { ad: 'baslangictaAc', deger: true }));
$('#kurulum-kapat').addEventListener('click', () => gonder('ayar', { ad: 'kurulumGoruldu', deger: true }));
$('#ayar-x-dugme').addEventListener('click', () => { if (d.x.durum === 'giris') { $('#ayarlar').close(); gonder('xGiris'); } else gonder('xCikis'); });
$('#muhabir-ekle').addEventListener('submit', (e) => {
  e.preventDefault();
  const f = new FormData(e.target);
  gonder('muhabirEkle', { ad: f.get('ad'), kullanici: f.get('kullanici') });
  e.target.reset();
});
document.addEventListener('keydown', (e) => {
  if (e.key === '/' && !/INPUT|SELECT/.test(document.activeElement.tagName) && !$('#ayarlar').open) { e.preventDefault(); $('#ara').focus(); }
  if (e.key === 'F5') { e.preventDefault(); gonder('yenile'); }
});

let cizilenGun = new Date().toDateString();
setInterval(() => {
  document.querySelectorAll('[data-zaman]').forEach((n) => { n.textContent = gecenSure(Number(n.dataset.zaman)); });
  if (cizilenGun !== new Date().toDateString()) { cizilenGun = new Date().toDateString(); akisCiz(); }   // gece yarısı "Bugün" başlığı kaysın
}, 20000);

suzgecleriCiz();
akisCiz();
if (kopru) kopru.addEventListener('message', (e) => al(e.data));
gonder('hazir');
