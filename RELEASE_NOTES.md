## 4.7.6

- Release version: `4.7.6`
- Coordination tag: `v4.7.6`

### Highlights
- amafu list now resolves four cloud roles: live-data, live-media, test-data, and test-media, with live and test as aliases for the data roles.
- Role lookup uses LiveDataCloud, LiveMediaCloud, TestDataCloud, and TestMediaCloud; legacy LiveCloud remains a fallback for live data, while legacy TestCloud is ignored.
- Unset optional roles exit with code 4, print an explanatory diagnostic to stderr, and emit empty stdout.

### Coordinated Dependencies
- Aligned with RAIkeep synchronized `4.7.6` line.
