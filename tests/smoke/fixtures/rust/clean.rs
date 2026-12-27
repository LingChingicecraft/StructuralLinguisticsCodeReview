//! 固定容量的环形缓冲区。
//!
//! 容量在构造时确定，之后不再改变；槽位按 head 起始循环使用。

/// 环形缓冲区。
pub struct Ring<T> {
    slots: Vec<Option<T>>,
    head: usize,
    count: usize,
    capacity: usize,
}

impl<T> Ring<T> {
    /// 创建缓冲区。
    ///
    /// capacity 必须为正整数；否则返回错误。
    pub fn new(capacity: usize) -> Result<Self, String> {
        if capacity < 1 {
            return Err("capacity 必须为正整数".to_string());
        }
        // 预分配 capacity 个空槽位。
        let mut slots = Vec::with_capacity(capacity);
        for _ in 0..capacity {
            slots.push(None);
        }
        Ok(Ring {
            slots,
            head: 0,
            count: 0,
            capacity,
        })
    }

    /// 写入一个元素。
    ///
    /// 已满时返回 false 且内容不变。
    pub fn push(&mut self, value: T) -> bool {
        if self.count == self.capacity {
            return false;
        }
        // 写入位置由 head 与 count 共同决定。
        let idx = (self.head + self.count) % self.capacity;
        self.slots[idx] = Some(value);
        self.count += 1;
        true
    }

    /// 取出一个元素。
    ///
    /// 为空时返回 None。
    pub fn pop(&mut self) -> Option<T> {
        if self.count == 0 {
            return None;
        }
        // 取出后 head 前进一格，旧槽位被清空。
        let value = self.slots[self.head].take();
        self.head = (self.head + 1) % self.capacity;
        self.count -= 1;
        value
    }

    /// 当前元素个数。
    pub fn size(&self) -> usize {
        self.count
    }
}
