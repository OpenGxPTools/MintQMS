/*
 * MintQMS search boxes (1.8.0): one search-as-you-type behaviour for every long pick list.
 *
 *  - <select data-search>                      a single choice; type to filter the list that came with the page
 *  - <select data-search data-source="/url">   the server sends the matches, 20 at a time ({results, pagination})
 *  - MQ.tagPicker(dropdownId, tagsId, hiddenId, inputName, chosen)
 *                                              a multi choice: pick in the box, the chosen items appear as removable
 *                                              chips underneath and are posted as hidden inputs named inputName
 *
 * Every word typed must appear (in any order, any case, accents ignored) in the item's text.
 * Texts come from window.MQ_SEARCH_TEXTS (set by _Layout in the page language).
 */
(function ($) {
    'use strict';
    if (!$ || !$.fn || !$.fn.select2) return;
    var T = window.MQ_SEARCH_TEXTS || {};
    var MQ = window.MQ = window.MQ || {};

    function fold(s) {
        return String(s || '').normalize('NFD').replace(/[̀-ͯ]/g, '').toLowerCase();
    }
    MQ.words = function (term) { return fold(term).split(/\s+/).filter(Boolean); };

    /** Select2 matcher: every typed word must appear in the option's text (or its data-search text). */
    MQ.matcher = function (params, data) {
        var words = MQ.words(params.term);
        if (!words.length) return data;
        if (data.children && data.children.length) {                 // option groups: keep the group if a child matches
            var kids = data.children.filter(function (c) { return MQ.matcher(params, c) !== null; });
            if (!kids.length) return null;
            var copy = $.extend(true, {}, data); copy.children = kids; return copy;
        }
        var extra = data.element && data.element.getAttribute ? (data.element.getAttribute('data-search') || '') : '';
        var text = fold((data.text || '') + ' ' + extra);
        for (var i = 0; i < words.length; i++) if (text.indexOf(words[i]) < 0) return null;
        return data;
    };

    MQ.language = function (el) {
        var none = (el && el.getAttribute('data-no-results')) || T.noResults;
        return {
            searching: function () { return T.searching; },
            loadingMore: function () { return T.loadingMore; },
            noResults: function () { return none; },
            errorLoading: function () { return T.errorLoading; },
            removeAllItems: function () { return T.clear; },
            removeItem: function () { return T.remove; }
        };
    };

    // Every Select2 box in MintQMS (also the ones set up by a page's own script) searches word by word.
    $.fn.select2.defaults.set('matcher', MQ.matcher);
    $.fn.select2.defaults.set('width', '100%');
    $.fn.select2.defaults.set('language', MQ.language(null));

    /** Turns a <select> into a search box (once). */
    MQ.searchBox = function (el, extra) {
        var $el = $(el);
        if (!$el.length || $el.hasClass('select2-hidden-accessible')) return $el;
        var empty = $el.find('option[value=""]').first();
        var modal = $el.closest('.modal');
        var noPlaceholder = $el.attr('data-placeholder') === 'none';   // a list the page refills: show its own first line
        var opts = {
            width: '100%',
            placeholder: noPlaceholder ? undefined : ($el.attr('data-placeholder') || (empty.length ? empty.text() : T.choose)),
            allowClear: !noPlaceholder && !el.multiple && empty.length > 0 && !$el.prop('required') && $el.attr('data-clear') !== 'false',
            language: MQ.language(el),
            matcher: MQ.matcher,
            dropdownParent: modal.length ? modal : $(document.body)
        };
        var src = $el.attr('data-source');
        if (src) {
            opts.ajax = {
                url: src, dataType: 'json', delay: 250, cache: false,
                data: function (p) { return { q: p.term || '', page: p.page || 1 }; }
            };
        }
        $el.select2($.extend(opts, extra || {}));
        $el.addClass('mq-search');
        // Select2 announces a change through jQuery only, which page code listening with addEventListener('change')
        // or onchange would not hear. Turn it into one real change event, heard once by every kind of listener.
        $el.on('change.mqbridge', function (e) {
            if (e.originalEvent || !e.isTrigger) return;          // a real event: let it through
            e.stopImmediatePropagation();                         // no other jQuery handler, no bubbling: the real event does it
            el.dispatchEvent(new Event('change', { bubbles: true }));
            // jQuery would still call an inline onchange="…" after this handler: it already ran with the real event
            var inline = el.onchange;
            if (inline) { el.onchange = null; setTimeout(function () { el.onchange = inline; }, 0); }
        });
        return $el;
    };

    /** A multi choice shown as chips under the box (the look of the older pickers, kept). */
    MQ.tagPicker = function (dropdownId, tagsId, hiddenId, inputName, chosen, extra) {
        var el = document.getElementById(dropdownId);
        if (!el) return null;
        var selected = {}, order = [];
        (chosen || []).forEach(function (it) {
            var id = String(it.id);
            if (!(id in selected)) { selected[id] = it.text; order.push(id); }
        });
        function render() {
            var tagsDiv = document.getElementById(tagsId), hiddenDiv = document.getElementById(hiddenId);
            tagsDiv.innerHTML = ''; hiddenDiv.innerHTML = '';
            order.forEach(function (id) {
                var badge = document.createElement('span');
                badge.className = 'badge bg-primary d-flex align-items-center gap-1 mq-chip';
                badge.setAttribute('data-id', id);
                badge.textContent = selected[id];
                var btn = document.createElement('button');
                btn.type = 'button'; btn.className = 'btn-close btn-close-white btn-sm ms-1';
                btn.style.fontSize = '0.6rem';
                btn.setAttribute('aria-label', T.remove || 'Remove');
                btn.addEventListener('click', function () { api.remove(id); });
                badge.appendChild(btn); tagsDiv.appendChild(badge);
                var input = document.createElement('input');
                input.type = 'hidden'; input.name = inputName; input.value = id;
                hiddenDiv.appendChild(input);
            });
            $(el).trigger('mq:changed', [order.slice()]);
        }
        var api = {
            add: function (id, text) {
                id = String(id);
                if (!id || id in selected) return;
                selected[id] = text; order.push(id); render();
            },
            remove: function (id) {
                id = String(id);
                if (!(id in selected)) return;
                delete selected[id]; order = order.filter(function (x) { return x !== id; }); render();
            },
            ids: function () { return order.slice(); },
            clear: function () { selected = {}; order = []; render(); }
        };
        el.mqPicker = api;
        MQ.searchBox(el, $.extend({ allowClear: false }, extra || {}));
        $(el).on('select2:select', function (e) {
            var d = e.params.data, opt = d.element;
            api.add(d.id, (opt && opt.getAttribute('data-text')) || d.text);
            $(el).val(null).trigger('change.select2');
        });
        render();
        return api;
    };

    // Boxes marked in the page set themselves up now (this script runs after the page body and before the page's
    // own scripts), and again when the page is ready for any added meanwhile; a box added later calls MQ.searchBox.
    function auto() {
        $('select[data-search]').each(function () {
            if (!this.closest('template') && !this.closest('.mq-template')) MQ.searchBox(this);
        });
    }
    auto();
    $(auto);
})(window.jQuery);
