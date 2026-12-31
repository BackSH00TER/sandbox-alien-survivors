# Alien Force Field

Trello167: https://trello.com/c/VgF1NXIo/167-add-a-force-field-shield-alien-tech-modifier

- A Rare, single-pick modifier in normal upgrade offers and rerolls. The existing
  10% Rare bucket is unchanged; it is shared with More Choices.
- Defaults: **three hits**, then **eight seconds** without protection, then all
  three charges return. Partly used fields do not recharge. Hits during recharge
  do not extend it. These conservative values are editable on GamePlayer under
  Force Field (capacity and recharge seconds).
- The host consumes one charge per validated positive incoming damage call,
  regardless of damage amount/type, before armor and health. Multi-component
  attacks can consume more than one charge. Existing armor costs, overflow,
  health damage and damage statistics are unchanged for unprotected hits.
- Invalid/nonpositive damage, dead players, god mode and revive invulnerability
  never consume charges. Explicit armor-bypassing damage also bypasses the field.
  No damage number, hurt sound or health-damage credit is emitted for blocked hits.
- Three cyan orbital rings surround a protected player. Remaining charges dim
  the rings, absorbed hits flash white, and depletion removes the field.
  The owner's HUD shows charges or a readable recharge countdown.
- Host-synchronized state drives every peer's visual, including late joins.
  Disconnect/rejoin retains remaining charges and cooldown (offline time does not
  recharge it). Death clears charges; revival must complete a fresh recharge.
  Disabled players cannot absorb hits; disabling hides the visual and freezes
  remaining state without resetting it, so disconnect cleanup cannot discard
  the saved state. Round end hides/clears protection. A new round's player has
  no modifier or field. Local visual objects are not networked/saved and are
  destroyed with their component/player.
- ID 40 is reserved for this modifier, leaving space for the separately developed
  Plasma modifiers (31 onward). Existing synchronized IDs are not renumbered.
