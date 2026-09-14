# Combat portrait notice

The character reference page and source image URLs are listed in
`../combat_portraits.jsonc`. The images are resized full-body game character renders
collected by the Chinese community site https://www.eftarkov.com/news/web_66.html.

Escape from Tarkov characters, renders, names, and other game materials remain the
property of Battlestate Games and its licensors. Verify redistribution requirements
before publishing a release package. The plugin loads these files as optional external
data and safely falls back to a text-only combat tooltip when they are absent.


BEAR / USEC portraits (updated 2026-09-14) are full-body standard-outfit
reference renders, replacing the earlier faction posters. They illustrate
faction clothing; the shared preview face does not define faction identity.
Sources:
- BEAR: https://www.eftarkov.com/news/1200.html
  (https://img.eftarkov.com/upFiles/infoImg/202310290628176602.webp)
- USEC: https://www.eftarkov.com/news/1233.html
  (https://img.eftarkov.com/upFiles/infoImg/202310290641201147.webp)

Packaged size: 384 x 768 RGBA PNG, with transparent background. To refresh only
these files, run `python tools/fetch_combat_portraits.py --only bear usec`.
