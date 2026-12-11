# Historical cost and weighted gold profit (#303–#306)

Use this skill when changing invoice acquisition, used gold, profit analysis, or related dashboard totals.

- Distinguish physical weight, historical purchase purity/deduction, book cost, and historical 750-equivalent value. In a trade-in, the intact used line creates a distinct product acquisition; its origin is the receiving invoice, even when that invoice is a sale. Never use the current sale or live price as purchase cost.
- Use ProductCostBasis.TryAllocate for proportional cost and reject over-allocation. For accounting, use the historical carrying amount and correct inventory ledger (normal inventory or molten inventory); reporting uses the allocated net purchase amount. Do not rewrite old ledger entries to correct a report.
- Weighted sales profit is net sale equivalent minus allocated acquisition equivalent at each document's own historical rate. Exclude tax, avoid counting hidden deduction profit twice, and keep unsupported units/rates or ambiguous stock origins visibly incomplete. Gross wage and seller-profit components are informational before discounts.
- Persist nullable historical snapshots for new transactions, without backfilling existing records. Used-gold purity can be inferred from an old saved amount only when the mathematical denominator and recovered purity are valid. Keep physical weight separate from payment valuation.
- Keep unchanged received products and barcodes on invoice edit; reject change/removal when dependent stock movements exist. Preserve quantity and count extra costs only once.
- Regression: dotnet test src/Tests/GoldEx.Tests.Server/GoldEx.Tests.Server.csproj --filter "FullyQualifiedName~WeightedGoldProfitSqlTester|FullyQualifiedName~ProfitAnalysis|FullyQualifiedName~MoltenGoldDeskSqlTester"; the SQL test uses an isolated LocalDB database. Run both app builds and node --test scripts/tests/*.test.mjs. See AGENTS.md for deployment and release rules.
