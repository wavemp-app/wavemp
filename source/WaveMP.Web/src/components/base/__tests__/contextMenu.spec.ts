import { afterAll, beforeAll, describe, expect, it } from 'vitest'
import { flushPromises, mount } from '@vue/test-utils'
import BaseContextMenu, { type MenuItem } from '../BaseContextMenu.vue'

const items: MenuItem[] = [
    { id: 'play', label: 'Play' },
    {
        id: 'rate',
        label: 'Rate',
        children: [
            { id: 'rate-0', label: 'No rating', checked: false },
            { id: 'rate-3', label: '3 stars', checked: true },
            { id: 'rate-5', label: '5 stars', checked: false, disabled: true },
        ],
    },
    { id: 'separator', separator: true },
    { id: 'details', label: 'Details' },
]

// jsdom has no Popover API and keeps the content of a closed popover from the focus. The stand-in
// shows a popover by taking its attribute away and hides it by giving it back.
beforeAll(() => {
    HTMLElement.prototype.showPopover = function (this: HTMLElement) {
        this.dataset.popover = this.getAttribute('popover') ?? 'auto'
        this.removeAttribute('popover')
    }
    HTMLElement.prototype.hidePopover = function (this: HTMLElement) {
        if (this.dataset.popover) {
            this.setAttribute('popover', this.dataset.popover)
            delete this.dataset.popover
        }
    }
})

afterAll(() => {
    // @ts-expect-error The stand-ins are removed again.
    delete HTMLElement.prototype.showPopover
    // @ts-expect-error The stand-ins are removed again.
    delete HTMLElement.prototype.hidePopover
})

async function open() {
    const wrapper = mount(BaseContextMenu, {
        props: { items, label: 'Song actions' },
        attachTo: document.body,
    })
    await wrapper.vm.openAt(10, 20)
    await flushPromises()
    return wrapper
}

function entry(id: string): HTMLButtonElement {
    return document.querySelector(`[data-item="${id}"]`) as HTMLButtonElement
}

function pointer(type: string, pointerType: string): Event {
    const event = new Event(type, { bubbles: true })
    Object.defineProperty(event, 'pointerType', { value: pointerType })
    return event
}

/** Presses an entry with a pointer and lets go: pointerdown, then a click that counts one press. */
async function press(id: string, pointerType: string): Promise<void> {
    entry(id).dispatchEvent(pointer('pointerdown', pointerType))
    entry(id).dispatchEvent(new MouseEvent('click', { bubbles: true, detail: 1 }))
    await flushPromises()
}

describe('BaseContextMenu', () => {
    it('marks an entry with a submenu and leaves its entries out of the menu itself', async () => {
        const wrapper = await open()

        const rate = entry('rate')
        expect(rate.getAttribute('aria-haspopup')).toBe('menu')
        expect(rate.getAttribute('aria-expanded')).toBe('false')
        expect(rate.querySelector('[data-part="submenu-indicator"]')).not.toBeNull()
        const submenu = document.getElementById(rate.getAttribute('aria-controls')!)!
        expect(submenu.dataset.kind).toBe('submenu')
        expect(submenu.querySelectorAll('[data-part="menu-item"]')).toHaveLength(0)
        expect(submenu.getAttribute('popover')).toBe('auto')
        expect(document.activeElement).toBe(entry('play'))
        wrapper.unmount()
    })

    it('opens the submenu with the right arrow key on the chosen entry and closes it with the left', async () => {
        const wrapper = await open()

        entry('play').dispatchEvent(
            new KeyboardEvent('keydown', { key: 'ArrowDown', bubbles: true }),
        )
        await flushPromises()
        expect(document.activeElement).toBe(entry('rate'))

        entry('rate').dispatchEvent(
            new KeyboardEvent('keydown', { key: 'ArrowRight', bubbles: true }),
        )
        await flushPromises()
        expect(entry('rate').getAttribute('aria-expanded')).toBe('true')
        expect(document.activeElement).toBe(entry('rate-3'))
        expect(entry('rate-3').getAttribute('role')).toBe('menuitemradio')
        expect(entry('rate-3').getAttribute('aria-checked')).toBe('true')

        entry('rate-3').dispatchEvent(
            new KeyboardEvent('keydown', { key: 'ArrowDown', bubbles: true }),
        )
        await flushPromises()
        // The disabled entry is skipped.
        expect(document.activeElement).toBe(entry('rate-0'))

        entry('rate-0').dispatchEvent(
            new KeyboardEvent('keydown', { key: 'ArrowLeft', bubbles: true }),
        )
        await flushPromises()
        expect(entry('rate').getAttribute('aria-expanded')).toBe('false')
        expect(document.activeElement).toBe(entry('rate'))
        wrapper.unmount()
    })

    it('keeps the submenu open when a mouse clicks the entry it opened on the way', async () => {
        const wrapper = await open()

        entry('rate').dispatchEvent(pointer('pointerenter', 'mouse'))
        await flushPromises()
        expect(entry('rate').getAttribute('aria-expanded')).toBe('true')

        await press('rate', 'mouse')
        expect(entry('rate').getAttribute('aria-expanded')).toBe('true')
        await press('rate', 'mouse')
        expect(entry('rate').getAttribute('aria-expanded')).toBe('true')
        wrapper.unmount()
    })

    it('opens the submenu with a tap and closes it with the next one', async () => {
        const wrapper = await open()

        await press('rate', 'touch')
        expect(entry('rate').getAttribute('aria-expanded')).toBe('true')
        await press('rate', 'touch')
        expect(entry('rate').getAttribute('aria-expanded')).toBe('false')
        await press('rate', 'pen')
        expect(entry('rate').getAttribute('aria-expanded')).toBe('true')
        await press('rate', 'pen')
        expect(entry('rate').getAttribute('aria-expanded')).toBe('false')
        wrapper.unmount()
    })

    it('emits the entry chosen in the submenu', async () => {
        const wrapper = await open()

        entry('rate').click()
        await flushPromises()
        entry('rate-0').click()
        await flushPromises()

        expect(wrapper.emitted('select')).toEqual([['rate-0']])
        expect(wrapper.vm.isOpen).toBe(false)
        wrapper.unmount()
    })

    it('opens a menu of choices above its button with the chosen entry focused', async () => {
        const choices: MenuItem[] = [
            { id: 'aurora', label: 'Aurora', checked: false },
            { id: 'nebula', label: 'Nebula', checked: true },
            { id: 'ember', label: 'Ember', checked: false },
        ]
        const wrapper = mount(BaseContextMenu, {
            props: { items: choices, label: 'Presets' },
            attachTo: document.body,
        })

        await wrapper.vm.openAnchored({ left: 40, top: 500, right: 240, bottom: 532 }, 'above')
        await flushPromises()

        const menu = wrapper.get('[data-part="context-menu"]')
        expect(menu.attributes('data-placement')).toBe('above')
        expect(menu.attributes('data-state')).toBe('open')
        expect(menu.attributes('style')).toContain('--wmp-menu-max-height: 492px')
        expect(menu.attributes('style')).toContain('--wmp-menu-anchor-width: 200px')
        expect(menu.attributes('style')).toContain('--wmp-menu-x: 40px')
        expect(document.activeElement).toBe(entry('nebula'))

        // Typing jumps to the entry with the letters.
        entry('nebula').dispatchEvent(new KeyboardEvent('keydown', { key: 'e', bubbles: true }))
        await flushPromises()
        expect(document.activeElement).toBe(entry('ember'))

        entry('ember').click()
        await flushPromises()
        expect(wrapper.emitted('select')).toEqual([['ember']])

        // A context menu at a point loses the limits of the menu above a button.
        await wrapper.vm.openAt(10, 20)
        await flushPromises()
        expect(menu.attributes('data-placement')).toBe('point')
        expect(menu.attributes('style')).not.toContain('--wmp-menu-max-height')
        wrapper.unmount()
    })

    it('opens a menu of choices as a sheet', async () => {
        const wrapper = mount(BaseContextMenu, {
            props: { items, label: 'Song actions' },
            attachTo: document.body,
        })

        await wrapper.vm.openAnchored({ left: 0, top: 300, right: 100, bottom: 340 }, 'sheet')
        await flushPromises()

        const menu = wrapper.get('[data-part="context-menu"]')
        expect(menu.attributes('data-placement')).toBe('sheet')
        expect(menu.attributes('style')).not.toContain('--wmp-menu-max-height')
        expect(document.activeElement).toBe(entry('play'))
        wrapper.unmount()
    })

    it('moves to an entry by its first letters in a context menu as well', async () => {
        const wrapper = await open()

        entry('play').dispatchEvent(new KeyboardEvent('keydown', { key: 'd', bubbles: true }))
        await flushPromises()
        expect(document.activeElement).toBe(entry('details'))
        wrapper.unmount()
    })

    it('shows entries with an address as links that open in a new tab', async () => {
        const wrapper = mount(BaseContextMenu, {
            props: {
                items: [
                    {
                        id: 'search-on',
                        label: 'Search on',
                        children: [
                            {
                                id: 'search-shop',
                                label: 'Shop',
                                href: 'https://shop.example/?q=a%20b',
                            },
                        ],
                    },
                ],
                label: 'Song actions',
            },
            attachTo: document.body,
        })
        // jsdom does not follow links; the browser opens the tab.
        const stop = (event: Event) => event.preventDefault()
        document.addEventListener('click', stop)
        let clicks = 0
        const count = () => clicks++
        await wrapper.vm.openAt(10, 20)
        entry('search-on').click()
        await flushPromises()

        const link = entry('search-shop') as unknown as HTMLAnchorElement
        link.addEventListener('click', count)
        expect(link.tagName).toBe('A')
        expect(link.getAttribute('role')).toBe('menuitem')
        expect(link.getAttribute('href')).toBe('https://shop.example/?q=a%20b')
        expect(link.getAttribute('target')).toBe('_blank')
        expect(link.getAttribute('rel')).toBe('noopener noreferrer')
        link.dispatchEvent(new KeyboardEvent('keydown', { key: ' ', bubbles: true }))
        await flushPromises()

        expect(clicks).toBe(1)
        expect(wrapper.emitted('select')).toBeUndefined()
        expect(wrapper.vm.isOpen).toBe(false)
        document.removeEventListener('click', stop)
        wrapper.unmount()
    })
})
