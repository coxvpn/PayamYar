<h1 align="center">Privacy Policy &amp; Data Safety</h1>

<p align="center">
  <b>PayamYar (پیام‌یار)</b> (<code>com.connectix.payamyar</code>) · Open-source Android SMS manager<br>
  By Mostafa Mandegari (مصطفی ماندگاری), based on <a href="https://github.com/MahdiyarGHD/GheychiApp">Gheychi</a> · License: GNU GPL-3.0
</p>

<p align="center">
  <a href="PRIVACY.fa.md">فارسی</a> ·
  <a href="README.en.md">README</a> ·
  <a href="https://github.com/MahdiyarGHD/sms-spam-dataset">Dataset &amp; model</a> ·
  <a href="https://github.com/coxvpn/PayamYar/issues">Issues</a>
</p>

---

> **Summary:** Your SMS messages and contacts stay on your phone. Spam detection runs offline on-device with a lightweight linear model, and text only leaves your phone if you explicitly choose to edit and submit a spam/ham report.

## 🔒 Local-Only Data & On-Device Processing

- **SMS messages:** Your SMS inbox, conversations, drafts, folders, pinned chats, scheduled sends, trash, and spam quarantine records are stored locally on your device (in Android's Telephony storage and the app's local SQLite database and preferences).
- **On-device spam filtering:** Spam classification runs locally on your phone using an embedded linear spam model. Incoming and historical messages are **never** automatically uploaded or sent to any server for filtering.
- **Contacts:** Saved contacts are read locally on your device to display contact names and photos and to avoid treating messages from known contacts as spam. Contact names, numbers, and photos never leave your device.
- **No user accounts:** PayamYar has no accounts, sign-in, or cloud sync service. Backups you export are files you create and keep yourself.

## 🌐 Network Requests & Optional Data Sharing

PayamYar does not run background telemetry or tracking. Network access (`INTERNET` / `ACCESS_NETWORK_STATE`) is used only for:

### Optional User-Initiated Spam / Not-Spam Reports
- **When it happens:** Only when you explicitly choose to report a message as **Spam** or **Not spam** and confirm sending in the editable preview dialog.
- **What is sent:** Phone numbers and web links are stripped automatically before the preview is shown, and you can edit or delete any personal details (such as names, OTP codes, or addresses) before tapping send. Only the edited message text and its label (`spam` or `ham`) are sent over HTTPS to a Google Form connected to the open-source [sms-spam-dataset](https://github.com/MahdiyarGHD/sms-spam-dataset) project.
- **What is not sent:** PayamYar does not attach your phone number, sender address, contacts, account info, or device advertising/hardware IDs to a report.

### AI Reply Suggestion (optional, off by default)
- Only if you enable it in Settings and enter your own Gemini API key. Only when you tap the ✨ button in a conversation are the last messages of that conversation sent to Google's Gemini service to draft a suggested reply; the suggestion is never sent automatically, and the key stays on your phone and is not in the backup file.

### Spam Detection Model Updates
- **When it happens:** Periodically (or when you tap to check in Settings) to check for newer public spam classification models.
- **What happens:** The app fetches the public `manifest-linear.json` and model file over HTTPS from the public GitHub repository [MahdiyarGHD/sms-spam-dataset](https://github.com/MahdiyarGHD/sms-spam-dataset). No SMS contents, contacts, or user identifiers are uploaded.

### App Updates
- The app checks the public GitHub Releases feed of [coxvpn/PayamYar](https://github.com/coxvpn/PayamYar) and downloads signed release APKs when you request an update.

## 📱 Permissions Used

| Permission | Purpose |
|---|---|
| `READ_SMS`, `RECEIVE_SMS`, `SEND_SMS`, `RECEIVE_MMS`, `RECEIVE_WAP_PUSH` | Core default SMS app functionality: reading, receiving, organizing, and sending messages. |
| `READ_CONTACTS` | Displaying contact names/photos and excluding saved contacts from spam filtering (local only). |
| `POST_NOTIFICATIONS` | Showing local message, delivery report, and daily spam summary notifications. |
| `WAKE_LOCK` | Briefly lighting the screen when a new message arrives, if you enable that option. |
| `SCHEDULE_EXACT_ALARM`, `RECEIVE_BOOT_COMPLETED` | Delivering scheduled messages and daily spam summary notifications on time and restoring alarms after reboot. |
| `INTERNET`, `ACCESS_NETWORK_STATE` | Public spam model updates, in-app updates, and optional user-confirmed spam/ham reports. |

## 🛡️ Ads, Analytics & Third-Party Trackers

- PayamYar contains **no advertisements**, **no analytics SDKs**, and **no crash-reporting or behavioral tracking SDKs**.
- Links you choose to tap inside SMS messages or Settings (such as Help & feedback or Privacy policy) open in your device's browser.

## 🗑️ Data Retention & Control

- **On-device data:** You can clear saved search queries and all quarantined spam records anytime in **Settings → Privacy & storage**, delete individual messages or empty Trash, or uninstall the app to remove its local database and preferences.
- **Voluntary spam reports:** Because submitted reports do not include user or device identifiers, individual anonymous entries sent to the public dataset cannot be tied back to you or removed after submission.

## 📬 Contact

If you have questions about this policy or want to report a privacy issue, please open an issue at [github.com/coxvpn/PayamYar/issues](https://github.com/coxvpn/PayamYar/issues).
