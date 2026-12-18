// ============================================================================
// AIO_Tools_ITHelpdesk — External Notification & Audit Report Configuration
// Copy this file to "config.js" next to Optimizer.exe (or configure via the
// "Application Config" menu inside the app and click "Save config.js").
//
// SECURITY RULE: Never commit "config.js" with real tokens/passwords to Git.
// Only configured & valid channels appear as active delivery targets in the UI.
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
