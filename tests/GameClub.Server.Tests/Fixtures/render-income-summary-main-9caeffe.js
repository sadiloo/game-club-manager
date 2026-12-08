function aggregateIncomeBreakdowns(body) {
  function collectDayRows(node) {
    if (!node) return [];
    if (Array.isArray(node.days) && node.days.length > 0) {
      return node.days.flatMap(collectDayRows);
    }
    return [node];
  }

  const dayRows = body?.days ? collectDayRows(body) : body ? [body] : [];
  const byStation = {};
  const byOperator = {};
  const destinationCards = {};

  for (const row of dayRows) {
    for (const s of row.byStation || []) {
      byStation[s.stationId] = (byStation[s.stationId] || 0) + Number(s.receivedMoneyToman || 0);
    }
    for (const o of row.byOperator || []) {
      byOperator[o.operatorId] = (byOperator[o.operatorId] || 0) + Number(o.receivedMoneyToman || 0);
    }
    for (const c of row.destinationCards || []) {
      destinationCards[c.destinationCardId] =
        (destinationCards[c.destinationCardId] || 0) + Number(c.totalToman || 0);
    }
  }

  return {
    byStation: Object.entries(byStation).map(([stationId, receivedMoneyToman]) => ({
      stationId,
      receivedMoneyToman,
    })),
    byOperator: Object.entries(byOperator).map(([operatorId, receivedMoneyToman]) => ({
      operatorId,
      receivedMoneyToman,
    })),
    destinationCards: Object.entries(destinationCards).map(([destinationCardId, totalToman]) => ({
      destinationCardId,
      totalToman,
    })),
  };
}

function gregorianDayRangeUtc(g) {
  const from = new Date(Date.UTC(g.year, g.month - 1, g.day, -3, -30, 0));
  const to = new Date(Date.UTC(g.year, g.month - 1, g.day, 20, 29, 59));
  return { fromUtc: from.toISOString(), toUtc: to.toISOString() };
}

function renderReportsTable(title, headers, rows) {
  const head = headers.map((h) => `<th>${h}</th>`).join("");
  const body = rows.map((r) => `<tr>${r.map((c) => `<td>${c}</td>`).join("")}</tr>`).join("");
  return `<h3>${title}</h3><table dir="rtl" border="1" cellpadding="4"><thead><tr>${head}</tr></thead><tbody>${body}</tbody></table>`;
}

function renderIncomeSummary(body) {
  const rollup = aggregateIncomeBreakdowns(body);
  const merged = {
    ...body,
    byStation: body.byStation?.length ? body.byStation : rollup.byStation,
    byOperator: body.byOperator?.length ? body.byOperator : rollup.byOperator,
    destinationCards: body.destinationCards?.length ? body.destinationCards : rollup.destinationCards,
  };
  const categories = renderReportsTable(
    "ستون‌های درآمد",
    ["بازی", "بوفه", "خدمات", "گرد کردن", "خدمت ویژه", "هدیه داده‌شده", "شارژ کیف", "دریافتی", "نقد", "کارتخوان", "کارت‌به‌کارت"],
    [
      [
        merged.playToman ?? 0,
        merged.buffetToman ?? 0,
        merged.servicesToman ?? 0,
        merged.roundingToman ?? 0,
        merged.surchargeToman ?? 0,
        merged.giftIssuedToman ?? 0,
        merged.walletTopUpToman ?? 0,
        merged.receivedMoneyToman ?? 0,
        merged.receivedCashToman ?? 0,
        merged.receivedCardReaderToman ?? 0,
        merged.receivedCardToCardToman ?? 0,
      ],
    ]
  );
  const byStation = (merged.byStation || []).map((s) => [s.stationId, s.receivedMoneyToman]);
  const byOperator = (merged.byOperator || []).map((o) => [o.operatorId, o.receivedMoneyToman]);
  const dest = (merged.destinationCards || []).map((d) => [d.destinationCardId, d.totalToman]);
  return (
    categories +
    renderReportsTable("بر اساس ایستگاه", ["ایستگاه", "دریافتی"], byStation.length ? byStation : [["—", 0]]) +
    renderReportsTable("بر اساس اپراتور", ["اپراتور", "دریافتی"], byOperator.length ? byOperator : [["—", 0]]) +
    renderReportsTable("کارت مقصد", ["کارت", "جمع"], dest.length ? dest : [["—", 0]])
  );
}

