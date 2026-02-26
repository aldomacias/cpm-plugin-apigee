# CyberArk CPM Apigee Rotation Plugin (Change Logic)

This project is a CyberArk CPM plugin for rotating Apigee app credentials.

## Scope
This README describes only the `Change.cs` flow (`CPMAction.changepass`).

## What `Change.cs` does
1. Reads required account properties from CyberArk:
   - `username` (Apigee app name)
   - `email` (developer email)
   - `organization` (Apigee organization)
   - `keyexpiresin` (new key expiration)
2. Reads passwords from CyberArk accounts:
   - Target account current password
   - Logon account password (Google service account JSON content)
3. Authenticates to Google Cloud and gets an OAuth access token.
4. Calls Apigee API to read current app credentials and API products.
5. Creates a new Apigee key for the same app/products.
6. Compares previous vs new credentials to identify the newly created key pair:
   - `consumerKey`
   - `consumerSecret`
7. Encrypts both values using `CASOSEncryptor`.
8. Returns encrypted values to CPM via `CPMEncryptedFileWriter`.

## Output back to CPM
`Change.cs` writes two encrypted values (key and secret) to the CPM encrypted output file, which CPM consumes as the rotated credential result.

## Error handling
- `401` maps to return code `8401`.
- `403` maps to return code `8403`.
- Other exceptions are mapped through `HandleGeneralError(...)`.

## Notes
- Return code `0` indicates success.
- Any non-zero plugin error code should include a useful `platformOutput.Message` for PVWA visibility.
