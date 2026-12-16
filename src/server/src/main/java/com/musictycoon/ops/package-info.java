/**
 * Operations console behind {@code /admin/api/ops/**} (FR-015): live telemetry, alerts, analytics, balance patches,
 * campaigns, risk cases, switches and the audit chain. Owner: Junsu.
 *
 * <p>The game features do not know this package. It watches them from outside (a servlet filter, a DataSource proxy,
 * a log appender and read-only queries) and acts through the same tables they already read: game_config, mail,
 * notification and account_sanction.
 */
package com.musictycoon.ops;
