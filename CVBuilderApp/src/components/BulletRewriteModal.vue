<template>
  <div v-if="isOpen" role="dialog" aria-modal="true" aria-label="Tối ưu bullet kinh nghiệm" class="fixed inset-0 z-[10001] flex items-center justify-center p-4">
    <!-- Backdrop -->
    <div class="absolute inset-0 bg-slate-900/60 backdrop-blur-xs transition-opacity" @click="handleClose"></div>

    <!-- Modal Box -->
    <div class="relative bg-white w-full max-w-2xl rounded-2xl shadow-2xl border border-slate-200 overflow-hidden flex flex-col max-h-[90vh] animate-in fade-in zoom-in-95 duration-200">
      
      <!-- Modal Header -->
      <div class="px-5 py-4 border-b border-slate-100 flex items-center justify-between bg-gradient-to-r from-slate-900 via-slate-800 to-slate-900 text-white shrink-0">
        <div class="flex items-center gap-3">
          <div class="w-9 h-9 bg-gradient-to-br from-blue-500 to-indigo-600 rounded-xl flex items-center justify-center shadow-md shadow-blue-500/30 shrink-0">
            <span class="text-lg">🎯</span>
          </div>
          <div>
            <h5 class="font-bold text-sm tracking-tight text-white flex items-center gap-2">
              AI Tối ưu Bullet Kinh nghiệm
              <span class="text-[10px] font-semibold uppercase tracking-wider px-2 py-0.5 rounded-full bg-blue-500/20 text-blue-300 border border-blue-400/30">Chuẩn ATS</span>
            </h5>
            <p class="text-xs text-slate-300">Động từ hành động mạnh mẽ • Giữ nguyên sự thật • Chống ảo giác số liệu</p>
          </div>
        </div>
        <button 
          type="button"
          @click="handleClose" 
          class="w-8 h-8 rounded-lg hover:bg-white/10 flex items-center justify-center text-slate-400 hover:text-white transition-colors cursor-pointer"
          title="Đóng (Esc)"
        >
          <svg class="w-5 h-5" fill="none" stroke="currentColor" viewBox="0 0 24 24"><path stroke-linecap="round" stroke-linejoin="round" stroke-width="2" d="M6 18L18 6M6 6l12 12"></path></svg>
        </button>
      </div>

      <!-- Modal Body -->
      <div class="p-5 overflow-y-auto space-y-4 flex-1">
        
        <!-- Trường hợp có nhiều bullet: hiển thị danh sách để người dùng chủ động chọn -->
        <div v-if="bulletList && bulletList.length > 1" class="space-y-1.5">
          <label class="text-xs font-bold text-slate-700 flex items-center justify-between">
            <span>Chọn dòng bullet bạn muốn tối ưu ({{ bulletList.length }} dòng):</span>
            <span class="text-[11px] font-normal text-slate-400">Click chọn dòng tương ứng</span>
          </label>
          <div class="max-h-36 overflow-y-auto space-y-1.5 border border-slate-200 rounded-xl p-2 bg-slate-50/70">
            <div 
              v-for="(b, idx) in bulletList" 
              :key="idx"
              @click="selectBulletItem(idx)"
              :class="[
                'p-2 rounded-lg text-xs cursor-pointer border transition-all flex items-start gap-2',
                currentSelectedIndex === idx 
                  ? 'bg-blue-50 border-blue-400 text-blue-900 font-medium shadow-xs ring-1 ring-blue-300' 
                  : 'bg-white border-slate-200 text-slate-700 hover:bg-slate-100/80'
              ]"
            >
              <span class="text-blue-500 shrink-0 font-bold mt-0.5">•</span>
              <span class="flex-1 break-words line-clamp-2">{{ b.text }}</span>
              <span v-if="currentSelectedIndex === idx" class="text-[10px] font-bold text-blue-600 shrink-0 bg-blue-100 px-1.5 py-0.5 rounded">Đang chọn</span>
            </div>
          </div>
        </div>

        <!-- Khối Câu gốc (Original Text) -->
        <div class="space-y-1.5">
          <div class="flex items-center justify-between">
            <label class="text-xs font-bold text-slate-700 flex items-center gap-1.5">
              <span class="w-2 h-2 rounded-full bg-slate-400"></span>
              <span>Dòng mô tả gốc (Trước):</span>
            </label>
            <span :class="['text-[11px] font-mono', currentOriginalText.length > 500 ? 'text-rose-600 font-bold' : 'text-slate-400']">
              {{ currentOriginalText.length }}/500 ký tự
            </span>
          </div>
          <textarea
            v-model="currentOriginalText"
            rows="2"
            class="w-full text-xs p-3 rounded-xl border border-slate-200 bg-slate-50 text-slate-800 font-normal outline-none focus:bg-white focus:border-blue-400 focus:ring-1 focus:ring-blue-400 transition-all shadow-inner resize-none"
            placeholder="Nhập hoặc dán nội dung bullet point cần viết lại..."
            @input="onOriginalTextInput"
          ></textarea>
        </div>

        <!-- Banner Cam kết Chống ảo giác (Strict Grounding) -->
        <div class="bg-amber-50/80 border border-amber-200/80 rounded-xl p-2.5 flex items-start gap-2 text-amber-900 text-[11px] leading-relaxed">
          <span class="text-amber-600 text-sm mt-[-1px]">🛡️</span>
          <div>
            <strong class="font-bold">Nguyên tắc giữ nguyên sự thật:</strong> AI sẽ diễn đạt lại thông tin bạn cung cấp bằng động từ hành động mạnh mẽ, <em>tuyệt đối không tự bịa đặt số liệu doanh thu, tỉ lệ % hoặc công nghệ</em> mà câu gốc không có.
          </div>
        </div>

        <!-- Thông báo lỗi (nếu có) -->
        <div v-if="errorMessage" class="bg-rose-50 border border-rose-200 rounded-xl p-3 flex items-start gap-2 text-rose-800 text-xs animate-in fade-in duration-150">
          <span class="text-rose-500 font-bold">⚠️</span>
          <div class="flex-1 break-words">{{ errorMessage }}</div>
        </div>

        <!-- Khối Đề xuất của AI (Suggested Diff) -->
        <div class="space-y-1.5">
          <div class="flex items-center justify-between">
            <label class="text-xs font-bold text-slate-700 flex items-center gap-1.5">
              <span class="w-2 h-2 rounded-full bg-emerald-500"></span>
              <span>Đề xuất từ AI (Sau - Có thể sửa trực tiếp):</span>
            </label>
            <span v-if="suggestedText" class="text-[10px] text-emerald-600 font-semibold bg-emerald-50 px-2 py-0.5 rounded-full border border-emerald-200">
              ✓ Đã tối ưu hóa
            </span>
          </div>

          <!-- Trạng thái Loading khi AI đang xử lý -->
          <div v-if="isLoading" class="p-6 border border-dashed border-blue-300 rounded-xl bg-blue-50/40 flex flex-col items-center justify-center gap-2">
            <svg class="w-6 h-6 animate-spin text-blue-600" fill="none" viewBox="0 0 24 24">
              <circle class="opacity-25" cx="12" cy="12" r="10" stroke="currentColor" stroke-width="4"></circle>
              <path class="opacity-75" fill="currentColor" d="M4 12a8 8 0 018-8V0C5.373 0 0 5.373 0 12h4zm2 5.291A7.962 7.962 0 014 12H0c0 3.042 1.135 5.824 3 7.938l3-2.647z"></path>
            </svg>
            <span class="text-xs text-blue-700 font-medium animate-pulse">AI đang phân tích và chuẩn hóa câu từ theo chuẩn ATS...</span>
          </div>

          <!-- Textarea cho phép xem và sửa câu đề xuất -->
          <div v-else>
            <textarea
              v-if="suggestedText"
              v-model="suggestedText"
              rows="3"
              class="w-full text-xs p-3 rounded-xl border border-emerald-300 bg-emerald-50/30 text-slate-900 font-medium outline-none focus:bg-white focus:border-emerald-500 focus:ring-2 focus:ring-emerald-400/20 transition-all shadow-xs resize-none"
              placeholder="Kết quả AI đề xuất sẽ xuất hiện tại đây..."
            ></textarea>
            
            <div v-else class="p-6 border border-slate-200 rounded-xl bg-slate-50 text-center text-xs text-slate-400 italic">
              Bấm nút "Tạo đề xuất AI" phía dưới để AI tối ưu dòng mô tả này.
            </div>
          </div>
        </div>

      </div>

      <!-- Modal Footer -->
      <div class="px-5 py-3 border-t border-slate-100 bg-slate-50/80 flex items-center justify-between shrink-0 gap-3">
        <!-- Nút Gọi AI / Thử lại -->
        <button
          type="button"
          @click="generateRewrite"
          :disabled="isLoading || !currentOriginalText.trim() || currentOriginalText.length > 500"
          class="inline-flex items-center gap-1.5 px-3.5 py-2 text-xs font-bold text-white bg-gradient-to-r from-blue-600 to-indigo-600 hover:from-blue-700 hover:to-indigo-700 rounded-xl shadow-xs disabled:opacity-50 transition-all cursor-pointer"
        >
          <span v-if="!isLoading">⚡ {{ suggestedText ? 'Thử phương án khác' : 'Tạo đề xuất AI' }}</span>
          <span v-else>Đang xử lý...</span>
        </button>

        <!-- Nhóm nút Hủy & Áp dụng -->
        <div class="flex items-center gap-2">
          <button
            type="button"
            @click="handleClose"
            class="px-3.5 py-2 text-xs font-semibold text-slate-600 hover:text-slate-800 hover:bg-slate-200/60 rounded-xl transition-colors cursor-pointer"
          >
            Hủy
          </button>
          <button
            type="button"
            @click="handleApply"
            :disabled="!suggestedText.trim() || isLoading"
            class="inline-flex items-center gap-1.5 px-4 py-2 text-xs font-bold text-white bg-emerald-600 hover:bg-emerald-700 rounded-xl shadow-xs disabled:opacity-40 transition-all cursor-pointer"
          >
            <span>✓ Áp dụng vào CV</span>
          </button>
        </div>
      </div>

    </div>
  </div>
</template>

<script setup>
import { ref, watch } from 'vue';

const props = defineProps({
  isOpen: {
    type: Boolean,
    default: false
  },
  initialOriginalText: {
    type: String,
    default: ''
  },
  bulletList: {
    type: Array,
    default: () => []
  },
  selectedIndex: {
    type: Number,
    default: 0
  },
  jobTitle: {
    type: String,
    default: 'Chuyên viên'
  }
});

const emit = defineEmits(['close', 'apply']);

const currentOriginalText = ref('');
const currentSelectedIndex = ref(0);
const suggestedText = ref('');
const isLoading = ref(false);
const errorMessage = ref('');

// Đồng bộ hóa khi modal mở lên hoặc props thay đổi
watch(() => props.isOpen, (val) => {
  if (val) {
    currentSelectedIndex.value = props.selectedIndex >= 0 ? props.selectedIndex : 0;
    if (props.initialOriginalText) {
      currentOriginalText.value = props.initialOriginalText;
    } else if (props.bulletList && props.bulletList.length > 0) {
      const idx = currentSelectedIndex.value;
      currentOriginalText.value = props.bulletList[idx] ? props.bulletList[idx].text : '';
    } else {
      currentOriginalText.value = '';
    }
    suggestedText.value = '';
    errorMessage.value = '';
    
    // Nếu có nội dung gốc hợp lệ, tự động gọi AI sinh câu gợi ý ngay khi mở
    if (currentOriginalText.value.trim() && currentOriginalText.value.length <= 500) {
      generateRewrite();
    }
  }
});

const selectBulletItem = (idx) => {
  currentSelectedIndex.value = idx;
  if (props.bulletList && props.bulletList[idx]) {
    currentOriginalText.value = props.bulletList[idx].text;
    suggestedText.value = '';
    errorMessage.value = '';
    generateRewrite();
  }
};

const onOriginalTextInput = () => {
  errorMessage.value = '';
};

const generateRewrite = async () => {
  const cleanInput = (currentOriginalText.value || '').trim();
  if (!cleanInput) {
    errorMessage.value = 'Vui lòng nhập nội dung dòng mô tả.';
    return;
  }
  if (cleanInput.length > 500) {
    errorMessage.value = `Độ dài dòng mô tả (${cleanInput.length} ký tự) vượt quá giới hạn 500 ký tự. Vui lòng rút gọn trước khi gửi AI.`;
    return;
  }

  isLoading.value = true;
  errorMessage.value = '';

  try {
    const res = await fetch('/AI/ProcessText', {
      method: 'POST',
      headers: { 'Content-Type': 'application/x-www-form-urlencoded' },
      body: new URLSearchParams({
        type: 'rewrite_bullet',
        content: cleanInput,
        context: props.jobTitle || 'Chuyên viên'
      })
    });

    const result = await res.json();
    if (result.success) {
      suggestedText.value = (result.data || '').trim();
    } else {
      errorMessage.value = result.data || 'Có lỗi xảy ra khi xử lý AI.';
    }
  } catch (err) {
    errorMessage.value = 'Không thể kết nối đến máy chủ AI: ' + err.message;
  } finally {
    isLoading.value = false;
  }
};

const handleApply = () => {
  const finalSuggested = (suggestedText.value || '').trim();
  if (!finalSuggested) return;

  emit('apply', {
    newText: finalSuggested,
    originalText: currentOriginalText.value.trim(),
    selectedIndex: currentSelectedIndex.value
  });
};

const handleClose = () => {
  emit('close');
};
</script>
