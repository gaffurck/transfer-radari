using System;
using System.Collections.Generic;

namespace TransferRadari
{
    // X, sayfalarının yaptığı her istek türüne 15 dakikalık ayrı bir pay veriyor ve kalanını her yanıtta söylüyor.
    // Pay biterse tweetler yeniden dolana kadar kesilir. Turlar bu yüzden, en çabuk bitecek payı dolacağı ana yayacak
    // kadar aralanır. (Ocak 2027: bir profil açılışı, 150'lik paydan iki istek harcıyordu.)
    class XPayi
    {
        class Pay
        {
            public int Kalan;
            public int Turda;       // son turda kaç istek harcandı
            public long Dolum;      // payın yeniden dolacağı an
        }

        readonly Dictionary<string, Pay> paylar = new Dictionary<string, Pay>();

        public void TurBasladi()
        {
            foreach (Pay p in paylar.Values) p.Turda = 0;
        }

        public void Harcandi(string istek, int kalan, long dolum)
        {
            Pay p;
            if (!paylar.TryGetValue(istek, out p)) paylar[istek] = p = new Pay();
            p.Kalan = kalan;
            p.Dolum = dolum;
            p.Turda++;
        }

        // Son tur kadar harcayacak yeni bir tur en erken ne zaman başlamalı? Kalan payın yettiği turlar ile dolum anındaki
        // tur, aradaki süreye eşit dağılır. Pay bir tura bile yetmiyorsa dolum anı beklenir.
        public long SonrakiTur(long simdi)
        {
            long enErken = simdi;
            foreach (Pay p in paylar.Values)
            {
                if (p.Turda == 0 || p.Dolum <= simdi) continue;
                enErken = Math.Max(enErken, simdi + (p.Dolum - simdi) / (p.Kalan / p.Turda + 1));
            }
            return enErken;
        }
    }
}
