#!/usr/bin/env python3
"""
Gets a Nintendo session token for the dashboard's Nintendo activity, using only Python's
standard library. It signs in the way the Nintendo Switch Parental Controls app does, so your
Switch must be linked to that app (restrictions can stay off).

    python tools/nintendo-session-token.py assets/nintendo-session-token.txt

1. Open the link it prints and sign in to your Nintendo account.
2. On the "Select this account" page, right-click the button and copy its link
   (it starts with npf54789befb391a838://auth).
3. Paste that link here within a few minutes; the token is written to the file you named.

The token only ever goes to accounts.nintendo.com and is never printed. Keep the file private:
it grants the same access as the Parental Controls app.
"""
import base64
import hashlib
import json
import secrets
import sys
import urllib.parse
import urllib.request
from pathlib import Path

CLIENT_ID = "54789befb391a838"
REDIRECT_URI = f"npf{CLIENT_ID}://auth"
SCOPES = [
    "openid", "user", "moonUser:administration", "moonDevice:create", "moonOwnedDevice:administration",
    "moonParentalControlSetting", "moonParentalControlSetting:update", "moonParentalControlSettingState",
    "moonPairingState", "moonSmartDevice:administration", "moonDailySummary", "moonMonthlySummary",
]


def b64url(data: bytes) -> str:
    return base64.urlsafe_b64encode(data).decode().rstrip("=")


def main() -> None:
    if len(sys.argv) != 2:
        sys.exit("Usage: python tools/nintendo-session-token.py <file to write the token to>")
    target = Path(sys.argv[1])

    verifier = b64url(secrets.token_bytes(32))
    query = urllib.parse.urlencode({
        "client_id": CLIENT_ID,
        "redirect_uri": REDIRECT_URI,
        "response_type": "session_token_code",
        "scope": " ".join(SCOPES),
        "session_token_code_challenge": b64url(hashlib.sha256(verifier.encode()).digest()),
        "session_token_code_challenge_method": "S256",
        "state": b64url(secrets.token_bytes(32)),
        "theme": "login_form",
    })
    print("Open this link, sign in, then copy the 'Select this account' button's link:\n")
    print(f"https://accounts.nintendo.com/connect/1.0.0/authorize?{query}\n")

    link = input("Paste the copied link: ").strip()
    fragment = urllib.parse.urlparse(link).fragment
    code = urllib.parse.parse_qs(fragment).get("session_token_code", [None])[0]
    if not code:
        sys.exit("That link has no session_token_code; copy the button's link again.")

    request = urllib.request.Request(
        "https://accounts.nintendo.com/connect/1.0.0/api/session_token",
        data=urllib.parse.urlencode({
            "client_id": CLIENT_ID,
            "session_token_code": code,
            "session_token_code_verifier": verifier,
        }).encode(),
        method="POST",
    )
    with urllib.request.urlopen(request, timeout=30) as response:
        token = json.load(response)["session_token"]

    target.parent.mkdir(parents=True, exist_ok=True)
    target.write_text(token)
    print(f"Saved the session token to {target}.")


if __name__ == "__main__":
    main()
