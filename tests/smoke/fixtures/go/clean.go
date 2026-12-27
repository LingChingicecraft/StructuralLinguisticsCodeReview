// Package ring 实现一个固定容量的环形缓冲区。
//
// 缓冲区的容量在构造时确定，之后不再改变。
package ring

import "errors"

// Ring 是一个固定容量的环形缓冲区。
// 槽位按 head 起始循环使用，count 记录当前元素个数。
type Ring struct {
	slots    []any
	head     int
	count    int
	capacity int
}

// New 创建缓冲区。
// capacity 必须为正整数；否则返回错误。
func New(capacity int) (*Ring, error) {
	if capacity < 1 {
		return nil, errors.New("capacity 必须为正整数")
	}
	return &Ring{slots: make([]any, capacity), capacity: capacity}, nil
}

// Push 写入一个元素。
// value 不得为 nil；已满时返回 false 且内容不变。
// 写入位置由 head 与 count 共同决定。
func (r *Ring) Push(value any) bool {
	if value == nil {
		panic("value 不得为 nil")
	}
	if r.count == r.capacity {
		return false
	}
	r.slots[(r.head+r.count)%r.capacity] = value
	r.count++
	return true
}

// Pop 取出一个元素。
// 为空时返回 nil。
// 取出后 head 前进一格，并清空旧槽位。
func (r *Ring) Pop() any {
	if r.count == 0 {
		return nil
	}
	value := r.slots[r.head]
	r.slots[r.head] = nil
	r.head = (r.head + 1) % r.capacity
	r.count--
	return value
}

// Size 返回当前元素个数。
func (r *Ring) Size() int {
	return r.count
}
