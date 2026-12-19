/*
 * MintQMS chart colours (1.8.0): one set of colours for every dashboard chart.
 *
 *  MQ.statusColours(keys[, enumType])  colours for statuses, by meaning, the same on every dashboard:
 *                              grey = new / draft, slate blue = being assessed or reviewed, yellow = waiting for a
 *                              decision, teal = work in progress, green = done, orange = on hold, red = rejected /
 *                              expired / overdue, light grey = ended (obsolete, withdrawn, cancelled).
 *                            Two statuses with the same meaning in one chart get two shades, never the same colour.
 *  MQ.categoryColours(n)     n distinct colours for categories that have no status meaning (types, categories).
 *
 * keys are the English status names (any spacing or case: "Pending Approval", "PendingApproval", "Issued / Active").
 * Meanings and colours: Resources/StatusColours/status-colours.json (one table for charts, badges and filters).
 */
(function () {
    'use strict';
    var MQ = window.MQ = window.MQ || {};

    // The table comes from Resources/StatusColours/status-colours.json (written into the page by _Layout), so charts,
    // badges and status filters always agree. { group: { statuses: [normalised names], chart: [shades] } }
    var DATA = window.MQ_STATUS_GROUPS || {}, TABLE = DATA.groups || {}, OVERRIDES = DATA.overrides || {};
    var SHADES = {}, GROUP = {};
    Object.keys(TABLE).forEach(function (g) {
        SHADES[g] = TABLE[g].chart || [];
        (TABLE[g].statuses || []).forEach(function (n) { GROUP[n] = g; });
    });
    var CATEGORIES = ['#0f766e', '#5b7fa6', '#ffc107', '#198754', '#fd7e14', '#6f42c1', '#dc3545', '#6c757d', '#14b8a6', '#d63384'];

    function norm(k) { return String(k || '').toLowerCase().replace(/[^a-z]/g, ''); }

    MQ.statusColours = function (keys, enumType) {   // enumType (e.g. "RiskStatus"): applies that module's exceptions
        var used = {}, nextCat = 0;
        return (keys || []).map(function (k) {
            var shades = SHADES[(enumType && OVERRIDES[enumType + '.' + norm(k)]) || GROUP[norm(k)]];
            if (shades) {
                for (var i = 0; i < shades.length; i++) if (!used[shades[i]]) { used[shades[i]] = 1; return shades[i]; }
            }
            while (nextCat < CATEGORIES.length && used[CATEGORIES[nextCat]]) nextCat++;   // unknown status: a free colour
            var c = CATEGORIES[nextCat % CATEGORIES.length]; nextCat++; used[c] = 1; return c;
        });
    };

    // Status bars in a dashboard table (<div class="progress-bar" data-status="…">) take the same colours as the chart.
    function colourBars() {
        var tables = {};
        Array.prototype.forEach.call(document.querySelectorAll('.progress-bar[data-status]'), function (b) {
            var t = b.closest('table') || document.body, id = t.dataset.mqBars || (t.dataset.mqBars = String(Object.keys(tables).length));
            (tables[id] = tables[id] || []).push(b);
        });
        Object.keys(tables).forEach(function (id) {
            var bars = tables[id], colours = MQ.statusColours(bars.map(function (b) { return b.getAttribute('data-status'); }),
                                                              bars[0].getAttribute('data-enum'));
            bars.forEach(function (b, i) { b.style.setProperty('background-color', colours[i], 'important'); });
        });
    }
    if (document.readyState === 'loading') document.addEventListener('DOMContentLoaded', colourBars); else colourBars();

    MQ.categoryColours = function (n) {
        var out = [];
        for (var i = 0; i < n; i++) out.push(CATEGORIES[i % CATEGORIES.length]);
        return out;
    };
})();
