# ADR-001: Slimes werden gebündelt in einer SlimeWorld berechnet

- Status: Proposed
- Date: 2026-12-28
- Owners: TBD

## Context
Das Spiel braucht normale Slimes in großer Zahl (Ziel: über 1000) auf Förderbändern und später lebende Slimes. Beide sollen dieselbe weiche Physik und Verformung benutzen. Die erste Fassung mit einem `CharacterController` und rund zehn Komponenten pro Slime brauchte bei 300 Slimes im Editor bereits 7 bis 14 ms.

## Options considered
1. Weiter pro Slime rechnen: einfach, aber für über 1000 Slimes zu teuer. Klebeverbindungen zwischen zwei Slimes haben keinen klaren Besitzer.
2. Echte Soft Bodies oder Partikel: genauer, aber ein Vielfaches an Rechenzeit oder eine zusätzliche Abhängigkeit.
3. Ein Rigidbody pro Slime für Schwerkraft und harte Kollision, dazu eine Szenenkomponente, die alle weichen Kräfte und Posen in Burst-Jobs rechnet.

## Decision
Option 3. `SlimeWorld` ist eine normale Komponente in der Szene, kein globaler Zugriffspunkt. Slimes finden sie über ihre Eltern-Hierarchie. Lebende Slimes ergänzen nur Komponenten, der Körper bleibt derselbe.

## Consequences
- Positive: 3000 Slimes sind möglich. Bänder, Wände und Spieler brauchen nur gewöhnliche Collider. Normal und lebend sind sauber getrennt.
- Negative / trade-offs: Slimes müssen unter einer `SlimeWorld` liegen, und es kann nur eine gleichzeitig laufen. Der Code setzt Burst und Collections voraus; sie kommen bisher nur indirekt über URP. Die Datenstruktur existiert doppelt, in C# und im Shader.

## Related
- Systems: `SYSTEMS/SLIME.md`
- ADRs: –
