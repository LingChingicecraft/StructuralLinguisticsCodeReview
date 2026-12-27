// Package pile 实现一个容器。
package pile

// Pile 是一个容器。
type Pile struct {
	items []any
}

// New 创建容器。
func New() *Pile {
	return &Pile{}
}

// Put 放入一个元素。
// v 不得为 nil。
func (p *Pile) Put(v any) {
	if v == nil {
		panic("v 不得为 nil")
	}
	p.items = append(p.items, v)
}

// Take 取出最后放入的元素。
// 容器为空时返回 nil。
func (p *Pile) Take() any {
	if len(p.items) == 0 {
		return nil
	}
	v := p.items[len(p.items)-1]
	p.items = p.items[:len(p.items)-1]
	return v
}

// Size 返回当前元素个数。
func (p *Pile) Size() int {
	return len(p.items)
}
