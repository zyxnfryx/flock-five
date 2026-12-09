# Flock Five age rating

Approved alongside the store listing by Brandon, 2026-12-02 4:53 PM PT. Replaces the older "9+ (or 12+), not Kids" answers, which predated Bird Poker, the honey badger and ads.

**Brandon, 2026-12-02 4:50 PM PT:** "Rate it 18+ to be safe."

## Decision
- **Apple: 18+.** Answer Simulated Gambling = **Frequent**. Australia still shows **R18+**.
- **Google Play (IARC):** answer honestly: simulated gambling yes, real-money gambling no. Expected ratings stay **ESRB Teen, PEGI 12, USK 12+, IARC 12+**, and **Australia R18+**. Play does not have an "18+ because we want to be safe" override; answering "real money gambling" would be false (coins can't be bought, the only IAP is `com.zfxgames.flockfive.noads`). Set the IARC target audience to **18+** (not children). The store badges on Play will still follow IARC's tables, so Apple 18+ and Play Teen can sit side by side except in Australia (R18+ on both).
- **Not Made for Kids / not child-directed** on both stores. That matches Brandon's 2026-10-23 rule (adult, not child-directed, for LevelPlay and store privacy).

## Why
- **Bird Poker is simulated gambling.** Video-poker-style betting with garden coins: bet, hold, draw, a random outcome, and you can lose the stake. Coins can't be bought with money, so this is not "Gambling" (real money) on Apple's form.
  - Apple: Infrequent simulated gambling is 13+; Frequent is 18+. Brandon chose Frequent, to be safe.
  - As of a later 4:49 PM decision, poker stays hidden until the player beats the first honey badger fight, then unlocks as a reward. That makes "Frequent" a conservative answer, not a description of the first session.
  - ESRB lists simulated gambling under Teen. PEGI and IARC put it at 12. Australia classifies any interactive simulated gambling as R18+, even when it is a small part of a game.
- **Honey badger:** cartoon or fantasy violence, Infrequent (slapstick only: Hot Sauce, Freeze Spray, no blood). That alone is 9+ on Apple and does not drive the rating.
- **Ads:** "Advertising: Yes" is 4+ on Apple.
- **Loot boxes: None.** Bee cards and the daily reward are free and can't be bought.
- **Contests, chat, user content, web access, location, medical, mature themes, profanity, sexuality, horror, alcohol, drugs, tobacco: None / No.**
- **Age assurance / parental controls:** No.

## Apple questionnaire answers (App Store Connect, iOS 26 scale)
| Item | Answer |
|---|---|
| Parental controls | No |
| Age assurance | No |
| Unrestricted web access | No |
| User-generated content | No |
| Messaging and chat | No |
| Advertising | Yes |
| Cartoon or fantasy violence | Infrequent |
| Realistic violence / guns / weapons | None |
| Profanity or crude humor | None |
| Horror or fear themes | None |
| Mature or suggestive themes | None |
| Sexual content or nudity | None |
| Alcohol, tobacco, drug use | None |
| Medical or treatment information / health topics | None |
| **Simulated gambling** | **Frequent** (Brandon, 4:50 PM PT, "to be safe") |
| Gambling (real money) | No |
| Contests | None |
| Loot boxes | None |
| Made for Kids | No |
Result: **18+** (R18+ in Australia).

## Google Play IARC answers (summary)
- Category: Game, Puzzle.
- Violence: yes, cartoon or fantasy, non-realistic, against a non-human character, no blood.
- Gambling: **simulated gambling, yes**. Real money: no. Currency can't be bought or cashed out.
- Users interact: no. Shares location: no. Digital purchases: yes (no-ads IAP).
- Ads: yes. Target audience: **18+** (not children).
Expected store badges: ESRB Teen, PEGI 12, USK 12, IARC 12+, ClassInd 12 (likely), Australia R18+.

## Privacy policy change (ZFX Site agent; do not edit from here)
The live page is https://zyxnfryx.github.io/zfx-legal/flock-five-privacy.html (HTTP 200, read 2026-12-02). Under the **Children** heading, the exact current sentences are:

> The game is intended for players aged 13 and older. It is not directed at children under 13, and we do not knowingly collect personal information from children.

Needed change so the policy matches the 18+ rating (leave the "we do not knowingly collect personal information from children" COPPA sentence in place):

> The game is intended for players aged 18 and older. It is not directed at children under 18, and we do not knowingly collect personal information from children.

Owned by the ZFX Site agent. This file does not edit that page.

## Copy to keep in line
- `LISTING.md` points at 18+, not 9+ or 13+.
- Data Safety (Play) and App Privacy (Apple) are unchanged by the rating answer. The ads SDKs are still ironSource/LevelPlay and Unity Ads.
- Crash reporting (Brandon, 4:50 PM PT): 1.0 ships with Xcode Organizer and Play vitals only. No crash SDK, so no new privacy labels.

## Sources (read 2026-12-02)
- Apple, Age ratings values and definitions: https://developer.apple.com/help/app-store-connect/reference/app-information/age-ratings-values-and-definitions/
- IARC ratings definitions: https://globalratings.com/ratings-definitions/
- Google Play content ratings: https://support.google.com/googleplay/answer/6209544
- Australian Classification, gambling-like content (2024-09-22): https://www.classification.gov.au/classification-ratings/new-classifications-for-gambling-content-video-games
