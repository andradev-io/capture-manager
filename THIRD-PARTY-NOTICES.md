# Third-party notices

Capture Manager includes the following third-party software. Each is used under the terms quoted or named below.
Versions are the ones the app is built with (`src/Domain/CodescoveryCaptureManager.Domain/CodescoveryCaptureManager.Domain.csproj`
and its NuGet restore). Used by the Invite feature (WebRTC sending, not in a release yet).

## SIPSorcery 10.0.21 and SIPSorceryMedia.Abstractions 10.0.21

- Project: https://github.com/sipsorcery-org/sipsorcery
- Licence: BSD 3-Clause with an additional use restriction (sections 1 and 2 below, copied from `LICENSE.md` in the
  NuGet package `sipsorcery` 10.0.21; `sipsorcerymedia.abstractions` 10.0.21 ships the same sections). Section 3 of that file,
  GNU LGPL v2.1, covers `SIPSorceryMedia.FFmpeg`, which Capture Manager does not use.

### 1. BSD 3-Clause "New" or "Revised" License

Copyright (c) 2006–2026 Aaron Clauson
All rights reserved.

Redistribution and use in source and binary forms, with or without modification, are permitted provided that the following conditions are met:

1. Redistributions of source code must retain the above copyright notice, this list of conditions and the following disclaimer.
2. Redistributions in binary form must reproduce the above copyright notice, this list of conditions and the following disclaimer in the documentation and/or other materials provided with the distribution.
3. Neither the name “SIP Sorcery,” nor “Aaron Clauson,” nor the names of any contributors may be used to endorse or promote products derived from this software without specific prior written permission.

THIS SOFTWARE IS PROVIDED BY THE COPYRIGHT HOLDERS AND CONTRIBUTORS “AS IS” AND ANY EXPRESS OR IMPLIED WARRANTIES, INCLUDING, BUT NOT LIMITED TO, THE IMPLIED WARRANTIES OF MERCHANTABILITY AND FITNESS FOR A PARTICULAR PURPOSE, ARE DISCLAIMED. IN NO EVENT SHALL THE COPYRIGHT OWNER OR CONTRIBUTORS BE LIABLE FOR ANY DIRECT, INDIRECT, INCIDENTAL, SPECIAL, EXEMPLARY, OR CONSEQUENTIAL DAMAGES (INCLUDING, BUT NOT LIMITED TO, PROCUREMENT OF SUBSTITUTE GOODS OR SERVICES; LOSS OF USE, DATA, OR PROFITS; OR BUSINESS INTERRUPTION) HOWEVER CAUSED AND ON ANY THEORY OF LIABILITY, WHETHER IN CONTRACT, STRICT LIABILITY, OR TORT (INCLUDING NEGLIGENCE OR OTHERWISE) ARISING IN ANY WAY OUT OF THE USE OF THIS SOFTWARE, EVEN IF ADVISED OF THE POSSIBILITY OF SUCH DAMAGE.

---

### 2. Additional Use Restriction

This software **must not be used** to further the apartheid policies of the state of Israel. Use, modification, or distribution **inside** Israel and the Occupied Territories is not permitted until the demands of the Boycott, Divestment and Sanctions (BDS) movement have been met:

* Israel has ended the occupation and colonization of all Arab lands occupied in 1967 and dismantled the Wall;
* Arab-Palestinian citizens of Israel have been granted full equality; and
* Palestinian refugees have obtained the right to return to their homes and properties as stipulated in UN Resolution 194.

For all other geographic regions **outside** of Israel and the Occupied Territories, use, modification, and distribution are permitted under the terms of the **BSD 3-Clause "New" or "Revised" License** above (Section 1), with **no additional restriction on commercial use** and **no requirement to license derivative works under any particular terms**.

This restriction is **not** intended to limit the rights of Israelis or any other people residing outside of Israel and the Occupied Territories.

In any instance where the BSD 3-Clause License conflicts with the above restriction, the above restriction shall be interpreted as superior, and all other non-conflicting provisions of the BSD 3-Clause license shall remain in effect.


---

## Packages SIPSorcery brings in

Licence identifier and copyright line as declared in each package's `.nuspec`. Their full licence texts are not reproduced here yet.

| Package | Version | Licence | Copyright (from the package) | Project |
|---|---|---|---|---|
| BouncyCastle.Cryptography | 2.7.0 | MIT | Copyright © Legion of the Bouncy Castle Inc. 2000-2026 | https://www.bouncycastle.org/stable/nuget/csharp/website |
| Concentus | 2.2.2 | BSD-style (licence file in the package) | © Xiph.Org Foundation, Skype Limited, CSIRO, Microsoft Corp. | https://github.com/lostromb/concentus |
| DnsClient | 1.8.0 | Apache-2.0 | Copyright (c) 2024 Michael Conrad | http://dnsclient.michaco.net/ |
| SIPSorcery.WebSocketSharp | 0.0.1 | MIT | sta.blockhead | https://github.com/sipsorcery/websocket-sharp |
| CommunityToolkit.HighPerformance | 8.4.2 | MIT | (c) .NET Foundation and Contributors. All rights reserved. | https://github.com/CommunityToolkit/dotnet |
