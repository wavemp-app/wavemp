import { afterEach, beforeEach, describe, expect, it } from 'vitest'
import { mount } from '@vue/test-utils'
import { h, nextTick } from 'vue'
import BaseList from '../BaseList.vue'
import { initialListBudget, setListFrameScheduler } from '../listRendering'

const columns = [
    { id: 'number', label: '#' },
    { id: 'title', label: 'Title' },
]

function rows(...ids: string[]) {
    return ids.map((id) => ({ id }))
}

function mountList(
    groups: { id: string; title?: string; position?: number; rows: { id: string }[] }[],
) {
    return mount(BaseList, {
        props: { columns, groups, label: 'Songs' },
        slots: {
            cell: ({ row, column }: { row: { id: string }; column: { id: string } }) =>
                h('span', `${column.id}:${row.id}`),
            'group-info': () => h('span', 'info'),
        },
        attachTo: document.body,
    })
}

describe('BaseList', () => {
    it('labels each group with its heading row', () => {
        const wrapper = mountList([
            { id: 'first', title: 'First Album', rows: rows('one', 'two') },
            { id: 'second', title: 'Second Album', rows: rows('three') },
        ])

        const groups = wrapper.findAll('[data-part="list-group"]')
        expect(groups).toHaveLength(2)
        for (const group of groups) {
            const title = group.get(
                '[data-part="list-group-header"] [data-part="list-group-title"]',
            )
            expect(group.attributes('aria-labelledby')).toBe(title.attributes('id'))
        }
        expect(groups[0]!.get('[data-part="list-group-title"]').text()).toBe('First Album')
        wrapper.unmount()
    })

    it('shows a group without title without a heading row and without a label', () => {
        const wrapper = mountList([{ id: 'list', rows: rows('one', 'two', 'three') }])

        const group = wrapper.get('[data-part="list-group"]')
        expect(group.attributes('role')).toBe('rowgroup')
        expect(group.attributes('aria-labelledby')).toBeUndefined()
        expect(group.find('[data-part="list-group-header"]').exists()).toBe(false)
        expect(group.find('[data-part="list-group-title"]').exists()).toBe(false)
        expect(group.findAll('[data-part="list-row"]')).toHaveLength(3)
        expect(wrapper.get('[data-part="list"]').attributes('aria-label')).toBe('Songs')
        wrapper.unmount()
    })

    it('moves through the rows of a group without title with the arrow keys', async () => {
        const wrapper = mountList([{ id: 'list', rows: rows('one', 'two') }])

        const [first, second] = wrapper.findAll('[data-part="list-row"]')
        expect(first!.attributes('tabindex')).toBe('0')
        await first!.trigger('keydown', { key: 'ArrowDown' })
        expect(second!.attributes('aria-selected')).toBe('true')
        expect(wrapper.emitted('update:selected')?.at(-1)).toEqual(['two'])
        wrapper.unmount()
    })
})

describe('BaseList over several frames', () => {
    const frames: (() => void)[] = []

    beforeEach(() => {
        frames.length = 0
        setListFrameScheduler({
            request: (callback) => frames.push(callback),
            cancel: () => undefined,
        })
    })

    afterEach(() => {
        setListFrameScheduler(null)
    })

    async function nextFrame() {
        frames.shift()?.()
        await nextTick()
        await nextTick()
    }

    function manyRows(prefix: string, count: number) {
        return rows(...Array.from({ length: count }, (_, index) => `${prefix}${index}`))
    }

    it('draws the first rows at once and the others in the next frames', async () => {
        const wrapper = mountList([
            { id: 'first', title: 'First', rows: manyRows('a', initialListBudget - 5) },
            { id: 'second', title: 'Second', rows: manyRows('b', 20) },
        ])

        expect(wrapper.findAll('[data-part="list-row"]')).toHaveLength(initialListBudget)
        expect(wrapper.findAll('[data-part="list-group"]')).toHaveLength(2)
        expect(frames).toHaveLength(1)

        while (frames.length > 0) {
            await nextFrame()
        }
        expect(wrapper.findAll('[data-part="list-row"]')).toHaveLength(initialListBudget + 15)
        wrapper.unmount()
    })

    it('leaves out the groups that have no drawn row yet', () => {
        const wrapper = mountList([
            { id: 'first', title: 'First', rows: manyRows('a', initialListBudget) },
            { id: 'second', title: 'Second', rows: manyRows('b', 5) },
        ])

        expect(wrapper.findAll('[data-part="list-group"]')).toHaveLength(1)
        wrapper.unmount()
    })

    it('draws only the new rows when a page is appended', async () => {
        const wrapper = mountList([{ id: 'list', rows: manyRows('a', 10) }])
        const firstRow = wrapper.get('[data-part="list-row"]').element

        await wrapper.setProps({ groups: [{ id: 'list', rows: manyRows('a', 60) }] })
        expect(wrapper.findAll('[data-part="list-row"]')).toHaveLength(10 + initialListBudget)
        expect(wrapper.get('[data-part="list-row"]').element).toBe(firstRow)

        while (frames.length > 0) {
            await nextFrame()
        }
        expect(wrapper.findAll('[data-part="list-row"]')).toHaveLength(60)
        wrapper.unmount()
    })

    it('draws a row at once when the focus moves to it', async () => {
        const wrapper = mountList([{ id: 'list', rows: manyRows('a', 80) }])
        const first = wrapper.get('[data-part="list-row"]')

        await first.trigger('keydown', { key: 'End' })
        await nextTick()
        await nextTick()

        const rowsShown = wrapper.findAll('[data-part="list-row"]')
        expect(rowsShown).toHaveLength(80)
        expect(document.activeElement).toBe(rowsShown.at(-1)!.element)
        wrapper.unmount()
    })

    it('draws a group at once for a jump to its position', async () => {
        const wrapper = mountList([
            { id: 'first', title: 'First', position: 0, rows: manyRows('a', 30) },
            { id: 'second', title: 'Second', position: 30, rows: manyRows('b', 30) },
        ])
        expect(wrapper.find('[data-position="30"]').exists()).toBe(false)

        ;(wrapper.vm as unknown as { revealPosition(position: number): void }).revealPosition(30)
        await nextTick()

        expect(wrapper.find('[data-position="30"]').exists()).toBe(true)
        expect(wrapper.findAll('[data-part="list-row"]')).toHaveLength(60)
        wrapper.unmount()
    })
})
