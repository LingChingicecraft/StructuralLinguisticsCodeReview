//! 容器：Deref 到内部切片，便于只读访问。

use std::ops::Deref;

/// 容器。
pub struct Pile<T> {
    items: Vec<T>,
}

impl<T> Pile<T> {
    /// 创建容器。
    pub fn new() -> Self {
        Pile { items: Vec::new() }
    }

    /// 放入一个元素。
    pub fn push(&mut self, v: T) {
        self.items.push(v);
    }

    /// 取出最后放入的元素；为空时返回 None。
    pub fn take(&mut self) -> Option<T> {
        self.items.pop()
    }

    /// 当前元素个数。
    pub fn size(&self) -> usize {
        self.items.len()
    }
}

/// 通过 Deref 暴露内部切片。
///
/// 这样调用方可以只读地使用 Pile 上的所有切片方法，
/// 而写入仍需经过 Pile 自身的方法。
impl<T> Deref for Pile<T> {
    type Target = [T];

    fn deref(&self) -> &[T] {
        &self.items
    }
}
