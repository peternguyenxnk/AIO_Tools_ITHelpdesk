// ============================================================================
// AIO_Tools_ITHelpdesk — External Notification & Audit Report Configuration
// Copy this file to "config.js" next to Optimizer.exe (or configure via the
// "Application Config" menu inside the app and click "Save config.js").
//
// SECURITY RULE: Never commit "config.js" with real tokens/passwords to Git.
// Only configured & valid channels appear as active delivery targets in the UI.
//
// DPAPI (Report & Dispatch > Privacy & Secrets): when you Save from the app,
// webhook URLs / bot tokens / SMTP password are encrypted with Windows DPAPI
// for your Windows account (%APPDATA%\AIO_Tools_ITHelpdesk\protected-secrets.json)
// and BLANKED in config.js. An old plaintext config.js still loads; the next
// Save migrates it. Copying config.js to another PC/user does not copy
// secrets - re-enter them there. Rollback: "Restore plaintext to config.js".
// ============================================================================
module.exports = {
  "organization": "MyLabs InfraOps",
  "auditorReplyEmail": "",
  "reportOutputFolder": "",
  "channels": {
    "msteams": {
      "enabled": false,
      "webhookUrl": ""
    },
    "slack": {
      "enabled": false,
      "webhookUrl": "",
      "botToken": "",
      "channelId": ""
    },
    "discord": {
      "enabled": false,
      "botToken": "",
      "channelId": ""
    },
    "telegram": {
      "enabled": false,
      "botToken": "",
      "chatId": ""
    },
    "email": {
      "enabled": false,
      "smtpHost": "smtp.example.org",
      "smtpPort": 587,
      "enableSsl": true,
      "username": "",
      "password": "",
      "fromAddress": "",
      "toAddresses": "",
      "replyToAddress": ""
    }
  }
};
