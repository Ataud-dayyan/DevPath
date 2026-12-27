# Free Permanent Email Relay via Google Apps Script (Works on Render Free Tier)

Render's free tier blocks outbound SMTP ports (`25`, `465`, `587`), and free email APIs either require a custom domain (Resend) or may pause new accounts (Brevo).

You can run a **100% free, permanent HTTPS email relay** on your own Google account in 2 minutes. It sends from your Gmail to **any** email address (up to 100 emails/day free) over standard HTTPS port `443`.

## 4-Step Setup

1. Open [script.google.com](https://script.google.com) while signed into your Gmail account and click **New Project**.
2. Replace everything in `Code.gs` with the script below, and set `RELAY_SECRET` to any long random passphrase (you will paste the exact same secret into Render):

```javascript
const RELAY_SECRET = 'REPLACE_WITH_A_LONG_RANDOM_SECRET_KEY';

function doPost(e) {
  try {
    const data = JSON.parse(e.postData.contents);
    if (!data.secret || data.secret !== RELAY_SECRET) {
      return ContentService.createTextOutput(JSON.stringify({ ok: false, error: 'Unauthorized' }))
        .setMimeType(ContentService.MimeType.JSON);
    }

    MailApp.sendEmail({
      to: data.to,
      subject: data.subject || 'Your DAYRO Academy sign-in link',
      name: data.fromName || 'DAYRO Academy',
      body: data.text || '',
      htmlBody: data.html || ''
    });

    return ContentService.createTextOutput(JSON.stringify({ ok: true }))
      .setMimeType(ContentService.MimeType.JSON);
  } catch (err) {
    return ContentService.createTextOutput(JSON.stringify({ ok: false, error: String(err) }))
      .setMimeType(ContentService.MimeType.JSON);
  }
}
```

3. Click **Deploy → New deployment**:
   - Type: **Web app**
   - Execute as: **Me**
   - Who has access: **Anyone**
   - Click **Deploy**, authorize Gmail permissions when prompted, and copy the **Web app URL** (`https://script.google.com/macros/s/.../exec`).
4. In your **Render Dashboard → Environment**, set:
   - `EMAIL_PROVIDER` = `Webhook`
   - `EMAIL_WEBHOOK_URL` = `<the Web app URL you copied>`
   - `EMAIL_WEBHOOK_SECRET` = `<the exact same RELAY_SECRET>`
   - `EMAIL_FROM_NAME` = `DAYRO Academy`
   - `APP_BASE_URL` = `https://devpath-3ycf.onrender.com`

Save changes on Render — email verification links will now deliver to **any** email address reliably!
