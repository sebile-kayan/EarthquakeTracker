# Abonelik ve Mail Koruması: Özet

Bu sayfa, abonelik formunun kötüye kullanılmasını (özellikle **mail bombardımanını**) nasıl engellediğimizi ve hangi kodun nerede durduğunu hatırlatmak için yazıldı.

---

## 1. Sorun neydi?

Abone formu herkese açık ve girilen e-posta adresinin **gerçekten o kişiye ait olduğunu** doğrulamıyor.

```
Ahmet, Ayşe'nin adresini (ayse@gmail.com) forma yazar
→ Sistem Ayşe'ye "Aboneliğinizi onaylayın" maili gönderir
→ Ahmet bunu yüzlerce kez tekrarlar (farklı IP'lerden bile)
```

Zararlar:
1. Ayşe'nin e-posta kutusu dolar (mail bombardımanı).
2. Brevo günlük kotası (300 mail) biter, gerçek abonelere deprem maili gidemez.
3. Ayşe "spam" derse gönderen itibarımız düşer, mailler spam'e düşer ya da Brevo hesabı kapanır.

---

## 2. Koruma katmanları (bir bakışta)

| # | Katman | Neyi engeller? | Nerede? |
|---|---|---|---|
| 1 | **Çift onay (double opt-in)** | Onaylamayan adres deprem maili almaz; sahte adres sisteme zarar vermez | `SubscriberService`, `SendConfirmationEmailJob` |
| 2 | **IP hız sınırı** | Tek IP'den çok sayıda form gönderme | `Program.cs` + `SubscribersController` |
| 3 | **Gerçek IP okuma** | Yayında proxy arkasında herkesin tek IP görünmesi, IP'nin sahte yazılması | `Program.cs` + `appsettings.json` |
| 4 | **Adres sınırı (6b)** | Aynı adrese art arda onay maili (farklı IP'lerden bile) | `SubscriberService`, `Subscriber` |
| 5 | **Onaysız kayıt temizliği** | Sahte/yarım kayıtların tabloda birikmesi | `CleanupUnconfirmedSubscribersJob` |
| 6 | **Aynı mesaj** | Bir adresin kayıtlı olup olmadığının ya da sınıra takılıp takılmadığının anlaşılması | `SubscribersController` |
| 7 | **Tahmin edilemez linkler** | Başkasının aboneliğini onaylama/silme | `Subscriber` (Guid token'lar) |
| 8 | **Hangfire şifresi** | Job panelinin herkese açık olması | `DashboardBasicAuthFilter` |

---

## 3. Bir form gönderimi nasıl işleniyor?

```
Kullanıcı formu gönderir (POST /Subscribers/Create)
        │
        ▼
[Katman 2] IP hız sınırı: bu IP 10 dakikada 5'ten fazla mı gönderdi?
        │ evet → "Çok fazla deneme yaptınız" (429), dur
        ▼ hayır
Form geçerli mi? (e-posta biçimi, il listede mi?) → geçersizse formu hatayla geri göster
        │
        ▼
SubscriberService.SubscribeAsync
   │
   ├─ Adres hiç yok        → yeni kayıt aç, sayaç = 1            → Created
   ├─ Adres zaten onaylı   → hiçbir şeye dokunma                 → AlreadySubscribed
   └─ Adres var, onaysız   → [Katman 4] mail hakkı al:
          10 dakika geçmiş VE 3 mail hakkı bitmemiş mi?
             evet → sayaç + 1, son gönderim = şimdi               → PendingConfirmation
             hayır → hiçbir şey değişmez                          → ConfirmationThrottled
        │
        ▼
Controller: sonuç Created veya PendingConfirmation ise onay maili kuyruğa atılır
            (AlreadySubscribed ve ConfirmationThrottled için mail GİTMEZ)
        │
        ▼
[Katman 6] Her durumda aynı mesaj gösterilir:
"Kaydınız alındı. Onay linki gönderildi; gelmezse spam'e bakın, hâlâ gelmediyse 10 dakika sonra tekrar deneyin."
```

---

## 4. Her katman ayrıntılı

### Katman 1: Çift onay
- Kayıt olan kişi `IsConfirmed = false` ile başlar. Onay mailindeki linke tıklayınca `true` olur.
- Deprem bildirimi **sadece onaylı** abonelere gider (`NotifySubscribersJob`).
- Sonuç: Ahmet, Ayşe'nin adresini yazsa bile Ayşe linke tıklamadıkça deprem maili gitmez. Ayşe'ye en fazla birkaç onay maili gider (katman 4 bunu sınırlar).

### Katman 2: IP hız sınırı
- Dosya: `Program.cs` içinde `AddRateLimiter` (politika adı `"subscribe"`).
- Kural: **Aynı IP, 10 dakikada en fazla 5 form gönderimi.** Fazlası 429 alır.
- Uygulanan yer: `SubscribersController` içinde **sadece POST `Create`** üzerinde `[EnableRateLimiting("subscribe")]`.
- Sayaç bellekte tutulur; uygulama yeniden başlarsa sıfırlanır.
- Değiştirmek için: `Program.cs` içinde `PermitLimit` ve `Window`.

### Katman 3: Gerçek IP okuma
- Yayında uygulamanın önünde proxy olursa herkes proxy'nin IP'siyle görünür; hız sınırı herkesi tek kişi sayardı.
- `Program.cs`: `ForwardedHeadersOptions` ayarı ve `app.UseForwardedHeaders()`. Proxy'nin ilettiği `X-Forwarded-For` başlığından gerçek IP okunur.
- **Güvenlik:** Sadece güvenilen proxy'nin başlığı kabul edilir. Aksi halde saldırgan başlığa sahte IP yazıp hız sınırını aşardı.
- Güvenilen proxy'ler `appsettings.json` içinde `ForwardedHeaders:KnownProxies` listesinden okunur. **Şu an boş** (sadece localhost güvenilir).
- **Yayında yapılacak:** Hosting seçilince proxy IP'sini bu listeye yaz.

### Katman 4: Adres sınırı (6b), mail bombardımanına karşı asıl önlem
- Kural: **Aynı adrese iki onay maili arasında en az 10 dakika. Onaylamayan adrese toplam en fazla 3 onay maili.**
- Değerler: `SubscriberService.cs` içinde `ConfirmationCooldownMinutes = 10` ve `MaxConfirmationMails = 3`.
- Veritabanında (`Subscriber` tablosu): `LastConfirmationSentAtUtc` (son mail zamanı), `ConfirmationSentCount` (kaç mail gitti). Migration: `AddConfirmationMailLimits`.
- **Neden tek SQL?** Hak alma işlemi `ExecuteUpdateAsync` ile **tek bir SQL** olarak yapılıyor: şartlar (10 dk, 3 hak) ve sayaç artışı aynı anda kontrol edilir. Önce okuyup sonra yazsaydık, aynı anda gelen yüzlerce istek hepsi "hak var" görüp geçebilirdi.
- IP'den bağımsız çalışır: saldırgan IP değiştirse de aynı adrese en fazla 3 mail gider.
- Mail gönderen yer: `SubscribersController` sadece `Created` ve `PendingConfirmation` sonuçlarında mail kuyruğa atar.
- Normal kullanıcıya etkisi: Yanlış adres yazan kişi beklemez (yeni adres = yeni sayaç). Sadece **aynı adresi** 10 dakika içinde tekrar yazarsa yeni mail gitmez.

### Katman 5: Onaysız kayıt temizliği
- Dosya: `Jobs/CleanupUnconfirmedSubscribersJob.cs`. İş `SubscriberService.DeleteUnconfirmedOlderThanAsync` içinde.
- Her gece **03:30** (Türkiye saati) çalışır: `IsConfirmed = false` ve 2 günden eski kayıtları siler. Onaylı aboneler asla silinmez.
- Ayarlar `appsettings.json` → `Jobs` bölümü: `CleanupUnconfirmedCron`, `UnconfirmedRetentionDays`.
- Hard delete: Silinen kaydın değeri yok, soft delete olsaydı unique e-posta index'i yüzünden aynı kişi yeniden kayıt olamazdı.
- Silinince sayaç da sıfırlanır (satır gittiği için).

### Katman 6: Aynı mesaj
- `SubscribersController`: sonuç ne olursa olsun kullanıcıya aynı başarı mesajı gösterilir. Saldırgan "bu adres kayıtlı mı", "sınıra takıldı mı" bilgisini öğrenemez.

### Katman 7: Tahmin edilemez linkler
- `ConfirmToken` ve `UnsubscribeToken`: her biri rastgele `Guid`.
- Onay linki sadece onay işini yapar, abonelikten çık linki sadece silme işini.
- Abonelikten çık: GET sadece "emin misin" sayfası gösterir, silme **POST** ile yapılır (mail tarayıcıları linkleri kendiliğinden açabilir).

### Katman 8: Hangfire paneli
- `/hangfire` şifreli (Basic Auth). Kod: `Helpers/DashboardBasicAuthFilter.cs`, ayar sınıfı `Options/DashboardAuthOptions.cs`, bağlama `Program.cs`.
- Kullanıcı adı/şifre **user-secrets**'ta (`HangfireDashboard:Username`, `HangfireDashboard:Password`). Yayında ortam değişkeni: `HangfireDashboard__Username` ve `HangfireDashboard__Password`.
- Şifre ayarlı değilse kimse giremez (fail closed). Sadece HTTPS üzerinden çalışır.

---

## 5. Dosya haritası

| Dosya | Bu konuda ne var? |
|---|---|
| `Entities/Subsciber.cs` | Token'lar, `IsConfirmed`, `LastConfirmationSentAtUtc`, `ConfirmationSentCount` |
| `Services/SubscriberService.cs` | `SubscribeAsync` (6b mantığı), `ConfirmAsync`, `UnsubscribeAsync`, `DeleteUnconfirmedOlderThanAsync` |
| `Controllers/SubscribersController.cs` | Form POST, hız sınırı etiketi, mail kuyruğa atma, aynı mesaj |
| `Jobs/SendConfirmationEmailJob.cs` | Onay mailini gönderir |
| `Jobs/CleanupUnconfirmedSubscribersJob.cs` | Gece temizliği |
| `Options/JobOptions.cs` + `appsettings.json` | Temizlik saati ve gün sayısı |
| `Program.cs` | Hız sınırı, ForwardedHeaders, Hangfire şifresi, temizlik job kaydı |
| `Helpers/DashboardBasicAuthFilter.cs`, `Options/DashboardAuthOptions.cs` | Hangfire paneli şifresi |
| `Migrations/*AddConfirmationMailLimits*` | İki yeni sütun |

---

## 6. Ayarlar nereden değişir?

| Ne | Nerede | Şu anki değer |
|---|---|---|
| IP başına form sayısı / süre | `Program.cs` → `PermitLimit`, `Window` | 5 / 10 dk |
| Aynı adrese bekleme süresi | `SubscriberService.cs` → `ConfirmationCooldownMinutes` | 10 dk |
| Aynı adrese toplam onay maili | `SubscriberService.cs` → `MaxConfirmationMails` | 3 |
| Onaysız kayıt saklama süresi | `appsettings.json` → `Jobs:UnconfirmedRetentionDays` | 2 gün |
| Temizlik saati | `appsettings.json` → `Jobs:CleanupUnconfirmedCron` | 03:30 |
| Güvenilen proxy IP'leri | `appsettings.json` → `ForwardedHeaders:KnownProxies` | boş |

---

## 7. Nasıl test edilir?

**Adres sınırı (6b):**
1. Mail alabildiğin yeni bir adresle kayıt ol (örn. `kendi+test1@gmail.com`). Mail hemen gelir, sayaç 1.
2. Aynı adresi hemen tekrar gönder: aynı mesaj görünür ama **mail gelmez**, sayaç 1 kalır.
3. Beklemeden denemek için süreyi geriye çek, sonra formu tekrar gönder:

```sql
UPDATE Subscribers SET LastConfirmationSentAtUtc = DATEADD(MINUTE, -11, GETUTCDATE()) WHERE Email = 'kendi+test1@gmail.com';
```

4. Kontrol:

```sql
SELECT Email, IsConfirmed, ConfirmationSentCount, LastConfirmationSentAtUtc FROM Subscribers;
```

5. 3 mail sonrası, süre dolsa bile mail gelmez.

**IP hız sınırı:** Formu geçersiz e-postayla (`abc`) art arda 6 kez gönder. 6. denemede "Çok fazla deneme yaptınız" yazısı çıkar.

**Temizlik job'ı:** 3 gün öncesine tarihli onaysız bir kayıt ekle, Hangfire'dan `cleanup-unconfirmed-subscribers` job'ını tetikle, kaydın silindiğini gör.

**Hangfire şifresi:** Gizli pencerede `/hangfire` aç, şifre penceresi gelmeli.

---

## 8. Neleri kapsamıyor? (bilinen sınırlar)

- **Çok sayıda farklı kurban adresi:** Saldırgan her istekte farklı bir adres yazarsa her birine 1 mail gider ve Brevo günlük kotasını bitirebilir. Çözüm fikirleri: günlük toplam onay maili üst sınırı ya da CAPTCHA (henüz yapılmadı).
- **IP sınırı bellekte:** Uygulama yeniden başlarsa sayaç sıfırlanır.
- **Gmail'in "Unsubscribe" butonu:** Brevo'nun listesine gider, bizim tablomuzdan silmez. `List-Unsubscribe` başlığı ile bizim linke yönlendirilecek (henüz yapılmadı).

---

## 9. Yayından önce kalanlar

- [ ] `List-Unsubscribe` başlığı
- [ ] AFAD kaynak belirtimi + yasal uyarı sayfası
- [ ] Loglama (hata takibi)
- [ ] Hosting seçimi: HTTPS, `Site:BaseUrl`, `ForwardedHeaders:KnownProxies`, secret'ları ortam değişkenine taşıma
- [ ] Kendi alan adı + SPF/DKIM (Brevo mailleri spam'e düşmesin)
- [ ] (Opsiyonel) Günlük toplam onay maili sınırı ya da CAPTCHA
